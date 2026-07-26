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
                // NOTE: Do not check ArchivedOnly here. In RimWorld, ArchivedOnly means
                // "not currently on the letter stack", so using it here prevents ReceiveLetter
                // from ever adding the letter.
                if (resolved)
                {
                    return false;
                }

                // Avoid LetterWithTimeout.TimeoutPassed: disappearAtTick==0 counts as expired.
                if (disappearAtTick > 0 && Find.TickManager.TicksGame >= disappearAtTick)
                {
                    return false;
                }

                return true;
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

                List<Pawn> joinable = JoinablePawns();

                DiaOption accept = new DiaOption("AcceptButton".Translate());
                accept.action = Accept;
                accept.resolveTree = true;
                if (joinable.Count == 0)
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

            // Timed out — only free foreign visitors leave.
            if (!resolved)
            {
                foreach (Pawn pawn in LivingPawns())
                {
                    if (!TravelingColonyPawnUtility.IsHeldByColony(pawn)
                        && !TravelingColonyPawnUtility.IsPlayerPawn(pawn))
                    {
                        MakeLeave(pawn);
                    }
                }
            }
        }

        private void Accept()
        {
            resolved = true;
            List<Pawn> joinable = JoinablePawns();
            foreach (Pawn pawn in joinable)
            {
                TravelingColonyPawnUtility.JoinAsColonist(pawn);
                GameComponent_TravelingColonyScheduler.Active?.UnregisterArrival(pawn);
            }

            TravelingColonyGifts.DeliverGiftsToColony(joinable, gifts);
            Find.LetterStack.RemoveLetter(this);
        }

        private void Reject()
        {
            resolved = true;
            foreach (Pawn pawn in LivingPawns())
            {
                // Prisoners/slaves stay; only free visitors are sent away.
                if (TravelingColonyPawnUtility.IsHeldByColony(pawn)
                    || TravelingColonyPawnUtility.IsPlayerPawn(pawn))
                {
                    TravelingColonyPawnUtility.ReleaseFromVisitorControl(pawn);
                    GameComponent_TravelingColonyScheduler.Active?.UnregisterArrival(pawn);
                    continue;
                }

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

        private List<Pawn> JoinablePawns()
        {
            // Free visitors only. Prisoners/slaves stay under vanilla custody (don't Accept-recruit them).
            return LivingPawns()
                .Where(p => !TravelingColonyPawnUtility.IsFreeColonist(p)
                    && !TravelingColonyPawnUtility.IsHeldByColony(p))
                .ToList();
        }

        private static void MakeLeave(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed)
            {
                return;
            }

            // Never force colony pawns (colonists, prisoners, slaves) to leave.
            if (TravelingColonyPawnUtility.IsHeldByColony(pawn)
                || TravelingColonyPawnUtility.IsPlayerPawn(pawn))
            {
                return;
            }

            Lord lord = pawn.GetLord();
            lord?.Notify_PawnLost(pawn, PawnLostCondition.ForcedByPlayerAction);

            GameComponent_TravelingColonyScheduler.Active?.UnregisterArrival(pawn);

            if (!pawn.Spawned)
            {
                if (!pawn.Discarded)
                {
                    Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
                }

                return;
            }

            TravelingColonyPawnUtility.CancelExitMapJob(pawn);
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
