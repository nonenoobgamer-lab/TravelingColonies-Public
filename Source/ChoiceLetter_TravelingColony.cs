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

            // Timed out — only free visitors leave. Prisoners stay under colony custody.
            if (!resolved)
            {
                foreach (Pawn pawn in LivingPawns())
                {
                    if (!TravelingColonyPawnUtility.IsHeldByColony(pawn)
                        && !TravelingColonyPawnUtility.IsFreeColonist(pawn))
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
                Lord lord = pawn.GetLord();
                lord?.Notify_PawnLost(pawn, PawnLostCondition.ForcedToJoinOtherLord);

                // Recruit prisoners/slaves the normal way before making them colonists.
                if (pawn.guest != null && (pawn.IsPrisoner || pawn.IsSlave))
                {
                    pawn.guest.SetGuestStatus(null);
                }

                if (pawn.Faction != Faction.OfPlayer)
                {
                    pawn.SetFaction(Faction.OfPlayer);
                }

                pawn.jobs?.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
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
                // Do not force prisoners/slaves out of cells — vanilla custody stays in control.
                if (TravelingColonyPawnUtility.IsHeldByColony(pawn))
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
            // Free visitors, or prisoners/slaves you can still recruit via Accept.
            return LivingPawns()
                .Where(p => !TravelingColonyPawnUtility.IsFreeColonist(p))
                .ToList();
        }

        private static void MakeLeave(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed)
            {
                return;
            }

            if (TravelingColonyPawnUtility.IsHeldByColony(pawn))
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
