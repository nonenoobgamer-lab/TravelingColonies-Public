using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace TravelingColonies
{
    public class IncidentWorker_TravelingColonyJoins : IncidentWorker
    {
        private const int MinPawns = 1;
        private const int MaxPawns = 5;
        private const int MinTraits = 2;
        private const int MaxTraits = 4;

        // Match the choice-letter timeout (1 day).
        private const int VisitDurationTicks = ChoiceLetter_TravelingColony.TimeoutTicks;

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
            if (pendingFaction == null)
            {
                Log.Warning("[TravelingColonies] No suitable non-player faction found for travelers.");
                return false;
            }

            List<Pawn> arrivals = new List<Pawn>(count);
            List<Thing> carriedGifts = new List<Thing>();
            for (int i = 0; i < count; i++)
            {
                Pawn pawn = GenerateTravelingColonist(pawnKind, pendingFaction);
                if (pawn == null)
                {
                    continue;
                }

                ApplySkills(pawn);
                ApplyRandomTraits(pawn);

                IntVec3 cell = CellFinder.RandomClosewalkCellNear(entryCell, map, 10);
                if (!cell.IsValid)
                {
                    cell = entryCell;
                }

                GenSpawn.Spawn(pawn, cell, map);
                arrivals.Add(pawn);
                carriedGifts.AddRange(TravelingColonyGifts.GiveCarriedGifts(pawn));
            }

            if (arrivals.Count == 0)
            {
                return false;
            }

            // Keep them on the map as visitors until the player chooses.
            LordJob_VisitColony visitJob = new LordJob_VisitColony(
                pendingFaction,
                entryCell,
                VisitDurationTicks);
            LordMaker.MakeNewLord(pendingFaction, visitJob, map, arrivals);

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
            letter.gifts = carriedGifts;
            letter.StartTimeout(ChoiceLetter_TravelingColony.TimeoutTicks);
            Find.LetterStack.ReceiveLetter(letter);

            return true;
        }

        private static Faction GetPendingFaction()
        {
            List<Faction> candidates = new List<Faction>();
            foreach (Faction faction in Find.FactionManager.AllFactionsVisible)
            {
                if (!faction.IsPlayer
                    && !faction.defeated
                    && !faction.HostileTo(Faction.OfPlayer)
                    && faction.def.humanlikeFaction
                    && faction != Faction.OfAncients
                    && faction != Faction.OfAncientsHostile)
                {
                    candidates.Add(faction);
                }
            }

            if (candidates.Count > 0)
            {
                return candidates.RandomElement();
            }

            Faction ancients = Find.FactionManager.OfAncients;
            if (ancients != null && !ancients.HostileTo(Faction.OfPlayer))
            {
                return ancients;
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

            if (ModsConfig.BiotechActive)
            {
                XenotypeDef xenotype = PickRandomXenotypeWithGenes();
                if (xenotype != null)
                {
                    request.ForcedXenotype = xenotype;
                }
            }

            Pawn pawn = PawnGenerator.GeneratePawn(request);

            // Ensure they have genes even if generation fell back to Baseliner.
            if (ModsConfig.BiotechActive && pawn?.genes != null)
            {
                EnsureHasGenes(pawn);
            }

            return pawn;
        }

        private static XenotypeDef PickRandomXenotypeWithGenes()
        {
            List<XenotypeDef> options = DefDatabase<XenotypeDef>.AllDefsListForReading
                .Where(x => x != null && x.genes != null && x.genes.Count > 0)
                .ToList();

            // Prefer non-Baseliner xenotypes so arrivals clearly "have genes".
            List<XenotypeDef> nonBaseline = options
                .Where(x => x != XenotypeDefOf.Baseliner)
                .ToList();

            if (nonBaseline.Count > 0)
            {
                return nonBaseline.RandomElement();
            }

            return options.Count > 0 ? options.RandomElement() : null;
        }

        private static void EnsureHasGenes(Pawn pawn)
        {
            if (pawn.genes.GenesListForReading != null
                && pawn.genes.GenesListForReading.Count > 0)
            {
                return;
            }

            XenotypeDef xenotype = PickRandomXenotypeWithGenes();
            if (xenotype != null)
            {
                pawn.genes.SetXenotype(xenotype);
            }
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

        private static void ApplyRandomTraits(Pawn pawn)
        {
            if (pawn?.story?.traits == null)
            {
                return;
            }

            // Wipe generated traits, then roll a fresh random set.
            List<Trait> existing = pawn.story.traits.allTraits.ToList();
            foreach (Trait trait in existing)
            {
                pawn.story.traits.RemoveTrait(trait, unsuppressConflicts: true);
            }

            List<TraitDef> pool = DefDatabase<TraitDef>.AllDefsListForReading
                .Where(td => td != null
                    && td.degreeDatas != null
                    && td.degreeDatas.Count > 0
                    && td.GetGenderSpecificCommonality(pawn.gender) > 0f)
                .ToList();

            if (pool.Count == 0)
            {
                return;
            }

            int targetCount = Rand.RangeInclusive(MinTraits, MaxTraits);
            int safety = 0;
            while (pawn.story.traits.allTraits.Count < targetCount && safety < 80)
            {
                safety++;
                TraitDef traitDef = pool.RandomElement();
                if (pawn.story.traits.HasTrait(traitDef))
                {
                    continue;
                }

                TraitDegreeData degreeData = traitDef.degreeDatas.RandomElement();
                Trait trait = new Trait(traitDef, degreeData.degree);
                pawn.story.traits.GainTrait(trait, suppressConflicts: true);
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
