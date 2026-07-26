using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace TravelingColonies
{
    public class ChoiceLetter_TravelingColony : ChoiceLetter
    {
        public List<Pawn> pawns = new List<Pawn>();

        public override bool CanShowInLetterStack
        {
            get
            {
                CleanupDeadPawns();
                return pawns.Count > 0 || ArchivedOnly;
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

                CleanupDeadPawns();

                DiaOption accept = new DiaOption("AcceptButton".Translate());
                accept.action = Accept;
                accept.resolveTree = true;
                if (pawns.Count == 0)
                {
                    accept.Disable("TravelingColonyNoPawnsLeft".Translate());
                }
                yield return accept;

                DiaOption reject = new DiaOption("RejectLetter".Translate());
                reject.action = Reject;
                reject.resolveTree = true;
                yield return reject;

                yield return Option_Postpone;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref pawns, "pawns", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (pawns == null)
                {
                    pawns = new List<Pawn>();
                }
                CleanupDeadPawns();
            }
        }

        private void Accept()
        {
            CleanupDeadPawns();
            foreach (Pawn pawn in pawns)
            {
                if (pawn.Faction != Faction.OfPlayer)
                {
                    pawn.SetFaction(Faction.OfPlayer);
                }

                pawn.jobs?.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
            }

            Find.LetterStack.RemoveLetter(this);
        }

        private void Reject()
        {
            CleanupDeadPawns();
            foreach (Pawn pawn in pawns.ToList())
            {
                MakeLeave(pawn);
            }

            Find.LetterStack.RemoveLetter(this);
        }

        private static void MakeLeave(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed)
            {
                return;
            }

            if (!pawn.Spawned)
            {
                if (!pawn.Discarded)
                {
                    Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
                }
                return;
            }

            pawn.SetFaction(null);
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

        private void CleanupDeadPawns()
        {
            pawns?.RemoveAll(p => p == null || p.Destroyed || p.Dead);
        }
    }
}
