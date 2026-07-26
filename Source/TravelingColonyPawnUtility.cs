using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TravelingColonies
{
    public static class TravelingColonyPawnUtility
    {
        public static bool IsHeldByColony(Pawn pawn)
        {
            return pawn != null
                && !pawn.Destroyed
                && !pawn.Dead
                && (pawn.IsPrisonerOfColony || pawn.IsSlaveOfColony);
        }

        public static bool IsPlayerPawn(Pawn pawn)
        {
            return pawn != null
                && !pawn.Destroyed
                && pawn.Faction == Faction.OfPlayer;
        }

        public static bool IsFreeColonist(Pawn pawn)
        {
            return IsPlayerPawn(pawn) && !pawn.IsPrisoner && !pawn.IsSlave;
        }

        /// <summary>
        /// One-shot handoff from visitor lord to vanilla AI. Does not spam-clear jobs.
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

            CancelExitMapJob(pawn);
        }

        public static void JoinAsColonist(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed)
            {
                return;
            }

            Lord lord = pawn.GetLord();
            if (lord != null)
            {
                lord.Notify_PawnLost(pawn, PawnLostCondition.ForcedToJoinOtherLord);
            }

            CancelExitMapJob(pawn);

            if (pawn.guest != null && (pawn.IsPrisoner || pawn.IsSlave || pawn.HostFaction != null))
            {
                pawn.guest.SetGuestStatus(null);
            }

            if (pawn.Faction != Faction.OfPlayer)
            {
                pawn.SetFaction(Faction.OfPlayer);
            }

            // Make sure no leave-map job is still running after the faction change.
            CancelExitMapJob(pawn);
        }

        public static void CancelExitMapJob(Pawn pawn)
        {
            if (pawn?.jobs == null)
            {
                return;
            }

            Job cur = pawn.jobs.curJob;
            if (cur != null && cur.exitMapOnArrival)
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
            }
        }
    }
}
