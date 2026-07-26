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

            List<Pawn> joined = new List<Pawn>(count);
            for (int i = 0; i < count; i++)
            {
                Pawn pawn = GenerateTravelingColonist(pawnKind);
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
                joined.Add(pawn);
            }

            if (joined.Count == 0)
            {
                return false;
            }

            string peopleWord = joined.Count == 1
                ? "TravelingColonyJoinsPerson".Translate()
                : "TravelingColonyJoinsPeople".Translate();

            Find.LetterStack.ReceiveLetter(
                "TravelingColonyJoinsLabel".Translate(),
                "TravelingColonyJoinsText".Translate(joined.Count, peopleWord),
                LetterDefOf.PositiveEvent,
                new LookTargets(joined));

            return true;
        }

        private static Pawn GenerateTravelingColonist(PawnKindDef pawnKind)
        {
            PawnGenerationRequest request = new PawnGenerationRequest(
                pawnKind,
                Faction.OfPlayer,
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
