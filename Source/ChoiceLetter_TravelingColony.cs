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
        public List<Pawn> pawns = new List<Pawn>();

        // Keep the letter until Accept/Reject. Do not auto-clear if pawns briefly despawn.
        public override bool CanShowInLetterStack => !ArchivedOnly;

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

                yield return Option_Postpone;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref pawns, "pawns", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && pawns == null)
            {
                pawns = new List<Pawn>();
            }

            // Never time out this decision letter.
            disappearAtTick = -1;
        }

        private void Accept()
        {
            foreach (Pawn pawn in LivingPawns())
            {
                Lord lord = pawn.GetLord();
                lord?.Notify_PawnLost(pawn, PawnLostCondition.ForcedToJoinOtherLord);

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
