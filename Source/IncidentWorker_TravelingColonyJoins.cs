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

            // Idle near the entry point. No auto-exit lord — letter timeout / reject handles leaving,
            // and arrested pawns stay under vanilla prisoner logic.
            LordJob_DefendPoint defendJob = new LordJob_DefendPoint(entryCell);
            LordMaker.MakeNewLord(pendingFaction, defendJob, map, arrivals);
            GameComponent_TravelingColonyScheduler.Active?.RegisterArrivals(arrivals);

            if (!TrySendOfferLetter(arrivals, carriedGifts, pendingFaction))
            {
                Log.Error("[TravelingColonies] Travelers arrived but the offer letter failed to send. Sending them away.");
                foreach (Pawn pawn in arrivals)
                {
                    GameComponent_TravelingColonyScheduler.Active?.UnregisterArrival(pawn);
                    ForceDespawnVisitor(pawn);
                }

                return false;
            }

            return true;
        }

        private static void ForceDespawnVisitor(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed)
            {
                return;
            }

            Lord lord = pawn.GetLord();
            lord?.Notify_PawnLost(pawn, PawnLostCondition.ExitedMap);

            if (pawn.Spawned)
            {
                pawn.DeSpawn(DestroyMode.Vanish);
            }

            if (!pawn.Destroyed && !pawn.Discarded)
            {
                Find.WorldPawns.PassToWorld(pawn, RimWorld.Planet.PawnDiscardDecideMode.Discard);
            }
        }

        private static bool TrySendOfferLetter(List<Pawn> arrivals, List<Thing> carriedGifts, Faction relatedFaction)
        {
            try
            {
                string peopleWord = arrivals.Count == 1
                    ? "TravelingColonyJoinsPerson".Translate()
                    : "TravelingColonyJoinsPeople".Translate();

                TaggedString label = "TravelingColonyJoinsLabel".Translate();
                TaggedString text = "TravelingColonyJoinsText".Translate(arrivals.Count, peopleWord);
                LookTargets targets = new LookTargets(arrivals);

                LetterDef letterDef = DefDatabase<LetterDef>.GetNamedSilentFail("TravelingColonyOffer");
                ChoiceLetter_TravelingColony letter = null;

                if (letterDef != null)
                {
                    Letter made = LetterMaker.MakeLetter(label, text, letterDef, targets, relatedFaction);
                    letter = made as ChoiceLetter_TravelingColony;
                }

                if (letter == null)
                {
                    // Fallback if the custom LetterDef/class failed to resolve.
                    letter = new ChoiceLetter_TravelingColony();
                    letter.def = letterDef ?? LetterDefOf.PositiveEvent;
                    letter.Label = label;
                    letter.Text = text;
                    letter.lookTargets = targets;
                    letter.relatedFaction = relatedFaction;
                    letter.ID = Find.UniqueIDsManager.GetNextLetterID();
                }

                letter.pawns = arrivals;
                letter.gifts = carriedGifts ?? new List<Thing>();
                letter.StartTimeout(ChoiceLetter_TravelingColony.TimeoutTicks);
                if (letter.disappearAtTick <= 0)
                {
                    letter.disappearAtTick = Find.TickManager.TicksGame + ChoiceLetter_TravelingColony.TimeoutTicks;
                }

                Find.LetterStack.ReceiveLetter(letter);
                return true;
            }
            catch (System.Exception e)
            {
                Log.Error("[TravelingColonies] Exception while sending offer letter:\n" + e);
                return false;
            }
        }

        private static Faction GetPendingFaction()
        {
            List<Faction> candidates = new List<Faction>();
            foreach (Faction faction in Find.FactionManager.AllFactionsListForReading)
            {
                if (faction == null || faction.IsPlayer || faction.defeated || faction.temporary)
                {
                    continue;
                }

                if (!faction.def.humanlikeFaction)
                {
                    continue;
                }

                if (faction == Faction.OfAncients || faction == Faction.OfAncientsHostile)
                {
                    continue;
                }

                if (!faction.HostileTo(Faction.OfPlayer))
                {
                    candidates.Add(faction);
                }
            }

            if (candidates.Count > 0)
            {
                return candidates.RandomElement();
            }

            // Non-hostile Ancients only — never spawn hostile factions as "visitors".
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

            // Only wipe non-gene traits. Removing gene-sourced traits also deletes Biotech genes.
            List<Trait> existing = pawn.story.traits.allTraits.ToList();
            foreach (Trait trait in existing)
            {
                if (trait.sourceGene != null)
                {
                    continue;
                }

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

            int geneTraitCount = pawn.story.traits.allTraits.Count(t => t.sourceGene != null);
            int targetCount = geneTraitCount + Rand.RangeInclusive(MinTraits, MaxTraits);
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
