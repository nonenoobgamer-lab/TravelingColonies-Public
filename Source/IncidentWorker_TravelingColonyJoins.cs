using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TravelingColonies
{
    public class IncidentWorker_TravelingColonyJoins : IncidentWorker
    {
        private const int MinPawns = 1;
        private const int MaxPawns = 5;

        protected override bool CanFireNowSub(IncidentParms parms)
        {
            return parms.target is Map map && map.mapPawns.FreeColonistsSpawnedCount > 0;
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            PawnKindDef pawnKind = def.pawnKind ?? DefDatabase<PawnKindDef>.GetNamed("TravelingColonist");

            int count = Rand.RangeInclusive(MinPawns, MaxPawns);
            if (!TryFindEntryCell(map, out IntVec3 entryCell))
            {
                return false;
            }

            Faction pendingFaction = GetPendingFaction();
            List<Pawn> arrivals = new List<Pawn>(count);
            for (int i = 0; i < count; i++)
            {
                Pawn pawn = GenerateTravelingColonist(pawnKind, pendingFaction);
                if (pawn == null)
                {
                    continue;
                }

                ApplySkills(pawn);

                IntVec3 cell = CellFinder.RandomClosewalkCellNear(entryCell, map, 10);
                if (!cell.IsValid)
                {
                    cell = entryCell;
                }

                GenSpawn.Spawn(pawn, cell, map);
                arrivals.Add(pawn);
            }

            if (arrivals.Count == 0)
            {
                return false;
            }

            string peopleWord = arrivals.Count == 1
                ? "TravelingColonyJoinsPerson".Translate()
                : "TravelingColonyJoinsPeople".Translate();

            LetterDef letterDef = DefDatabase<LetterDef>.GetNamed("TravelingColonyOffer");
            ChoiceLetter_TravelingColony letter = (ChoiceLetter_TravelingColony)LetterMaker.MakeLetter(
                "TravelingColonyJoinsLabel".Translate(),
                "TravelingColonyJoinsText".Translate(arrivals.Count, peopleWord),
                letterDef,
                new LookTargets(arrivals));
            letter.pawns = arrivals;
            Find.LetterStack.ReceiveLetter(letter);

            return true;
        }

        private static Faction GetPendingFaction()
        {
            // Keep them non-colonists until the player accepts.
            Faction ancients = Find.FactionManager.OfAncients;
            if (ancients != null && !ancients.HostileTo(Faction.OfPlayer))
            {
                return ancients;
            }

            foreach (Faction faction in Find.FactionManager.AllFactionsVisible)
            {
                if (!faction.IsPlayer
                    && !faction.HostileTo(Faction.OfPlayer)
                    && faction.def.humanlikeFaction)
                {
                    return faction;
                }
            }

            return null;
        }

        private static Pawn GenerateTravelingColonist(PawnKindDef pawnKind, Faction faction)
        {
            PawnGenerationRequest request = new PawnGenerationRequest(
                pawnKind,
                faction,
                PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true,
                canGeneratePawnRelations: true,
                colonistRelationChanceFactor: 0.1f,
                allowPregnant: false);

            return PawnGenerator.GeneratePawn(request);
        }

        private static void ApplySkills(Pawn pawn)
        {
            if (pawn?.skills == null)
            {
                return;
            }

            SkillRecord medicine = pawn.skills.GetSkill(SkillDefOf.Medicine);
            if (medicine != null && !medicine.TotallyDisabled)
            {
                medicine.Level = 20;
            }

            SkillRecord intellectual = pawn.skills.GetSkill(SkillDefOf.Intellectual);
            if (intellectual != null && !intellectual.TotallyDisabled)
            {
                intellectual.Level = Rand.RangeInclusive(0, 20);
            }
        }

        private static bool TryFindEntryCell(Map map, out IntVec3 cell)
        {
            if (RCellFinder.TryFindRandomPawnEntryCell(out cell, map, CellFinder.EdgeRoadChance_Neutral))
            {
                return true;
            }

            cell = CellFinder.RandomEdgeCell(map);
            return cell.IsValid && cell.Standable(map);
        }
    }
}
