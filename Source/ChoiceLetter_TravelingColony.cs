using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TravelingColonies
{
    public class ChoiceLetter_TravelingColony : ChoiceLetter
    {
        public const int TimeoutTicks = 60000; // 1 in-game day

        public List<Pawn> pawns = new List<Pawn>();
        public List<Thing> gifts = new List<Thing>();
        private bool resolved;

        public override bool CanShowInLetterStack
        {
            get
            {
                if (ArchivedOnly)
                {
                    return false;
                }

                // Respect the 1-day LetterWithTimeout expiry.
                return !TimeoutPassed;
            }
        }

        public override IEnumerable<DiaOption> Choices
        {
            get
            {
                if (ArchivedOnly)
                {
                    yield return Option_Close;
                    yield break;
                }

                List<Pawn> living = LivingPawns();

                DiaOption accept = new DiaOption("AcceptButton".Translate());
                accept.action = Accept;
                accept.resolveTree = true;
                if (living.Count == 0)
                {
                    accept.Disable("TravelingColonyNoPawnsLeft".Translate());
                }

                yield return accept;

                DiaOption reject = new DiaOption("RejectLetter".Translate());
                reject.action = Reject;
                reject.resolveTree = true;
                yield return reject;

                if (!LastTickBeforeTimeout)
                {
                    yield return Option_Postpone;
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref pawns, "pawns", LookMode.Reference);
            Scribe_Collections.Look(ref gifts, "gifts", LookMode.Reference);
            Scribe_Values.Look(ref resolved, "resolved", false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (pawns == null)
                {
                    pawns = new List<Pawn>();
                }

                if (gifts == null)
                {
                    gifts = new List<Thing>();
                }

                gifts.RemoveAll(t => t == null || t.Destroyed);
            }
        }

        public override void Removed()
        {
            base.Removed();

            // Timed out with no decision — send them away.
            if (!resolved)
            {
                foreach (Pawn pawn in LivingPawns())
                {
                    if (pawn.Faction != Faction.OfPlayer)
                    {
                        MakeLeave(pawn);
                    }
                }
            }
        }

        private void Accept()
        {
            resolved = true;
            List<Pawn> living = LivingPawns();
            foreach (Pawn pawn in living)
            {
                Lord lord = pawn.GetLord();
                lord?.Notify_PawnLost(pawn, PawnLostCondition.ForcedToJoinOtherLord);

                if (pawn.Faction != Faction.OfPlayer)
                {
                    pawn.SetFaction(Faction.OfPlayer);
                }

                pawn.jobs?.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
            }

            TravelingColonyGifts.DeliverGiftsToColony(living, gifts);
            Find.LetterStack.RemoveLetter(this);
        }

        private void Reject()
        {
            resolved = true;
            foreach (Pawn pawn in LivingPawns())
            {
                MakeLeave(pawn);
            }

            Find.LetterStack.RemoveLetter(this);
        }

        private List<Pawn> LivingPawns()
        {
            if (pawns == null)
            {
                return new List<Pawn>();
            }

            return pawns.Where(p => p != null && !p.Destroyed && !p.Dead).ToList();
        }

        private static void MakeLeave(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed)
            {
                return;
            }

            Lord lord = pawn.GetLord();
            lord?.Notify_PawnLost(pawn, PawnLostCondition.ForcedByPlayerAction);

            if (!pawn.Spawned)
            {
                if (!pawn.Discarded)
                {
                    Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
                }

                return;
            }

            if (pawn.Faction != null && pawn.Faction.IsPlayer)
            {
                pawn.SetFaction(null);
            }

            pawn.jobs?.StopAll();

            if (RCellFinder.TryFindBestExitSpot(pawn, out IntVec3 exitCell))
            {
                Job job = JobMaker.MakeJob(JobDefOf.Goto, exitCell);
                job.exitMapOnArrival = true;
                job.expiryInterval = 15000;
                job.expireRequiresEnemiesNearby = false;
                pawn.jobs.StartJob(job, JobCondition.InterruptForced);
            }
            else
            {
                pawn.DeSpawn(DestroyMode.Vanish);
                Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
            }
        }
    }
}
