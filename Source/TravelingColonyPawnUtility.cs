using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TravelingColonies
{
    public static class TravelingColonyPawnUtility
    {
        /// <summary>
        /// True when the pawn is under colony custody and must not be forced to leave.
        /// </summary>
        public static bool IsHeldByColony(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed || pawn.Dead)
            {
                return false;
            }

            if (pawn.IsPrisonerOfColony || pawn.IsSlaveOfColony)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// True when the pawn already joined as a free colonist.
        /// </summary>
        public static bool IsFreeColonist(Pawn pawn)
        {
            return pawn != null
                && !pawn.Destroyed
                && pawn.Faction == Faction.OfPlayer
                && !pawn.IsPrisoner
                && !pawn.IsSlave;
        }

        /// <summary>
        /// Detach from visitor lord and cancel exit-map jobs so vanilla prisoner AI can run.
        /// </summary>
        public static void ReleaseFromVisitorControl(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed)
            {
                return;
            }

            Lord lord = pawn.GetLord();
            if (lord != null)
            {
                lord.Notify_PawnLost(pawn, PawnLostCondition.MadePrisoner);
            }

            if (pawn.jobs == null)
            {
                return;
            }

            Job cur = pawn.jobs.curJob;
            if (cur != null && cur.exitMapOnArrival)
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
            }

            // Clear queued leave jobs as well.
            pawn.jobs.ClearQueuedJobs();
        }
    }
}
