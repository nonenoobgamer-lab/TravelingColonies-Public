using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TravelingColonies
{
    /// <summary>
    /// Fires the traveling colony join incident every 2–6 in-game days,
    /// and hands arrested travelers off to vanilla prisoner logic once.
    /// </summary>
    public class GameComponent_TravelingColonyScheduler : GameComponent
    {
        public const int MinIntervalDays = 2;
        public const int MaxIntervalDays = 6;
        public const int TicksPerDay = 60000;

        private int nextEventTick;
        private List<Pawn> pendingArrivals = new List<Pawn>();

        public GameComponent_TravelingColonyScheduler(Game game)
        {
        }

        public static GameComponent_TravelingColonyScheduler Active =>
            Current.Game?.GetComponent<GameComponent_TravelingColonyScheduler>();

        public void RegisterArrivals(IEnumerable<Pawn> pawns)
        {
            if (pawns == null)
            {
                return;
            }

            foreach (Pawn pawn in pawns)
            {
                if (pawn != null && !pendingArrivals.Contains(pawn))
                {
                    pendingArrivals.Add(pawn);
                }
            }
        }

        public void UnregisterArrival(Pawn pawn)
        {
            if (pawn != null)
            {
                pendingArrivals.Remove(pawn);
            }
        }

        public override void StartedNewGame()
        {
            ScheduleNext();
        }

        public override void LoadedGame()
        {
            if (nextEventTick <= 0)
            {
                ScheduleNext();
            }

            pendingArrivals?.RemoveAll(p => p == null || p.Destroyed);
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 30 == 0)
            {
                EnforceCustodyLogic();
            }

            if (Find.TickManager.TicksGame < nextEventTick)
            {
                return;
            }

            TryFireIncident();
            ScheduleNext();
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref nextEventTick, "nextEventTick", 0);
            Scribe_Collections.Look(ref pendingArrivals, "pendingArrivals", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && pendingArrivals == null)
            {
                pendingArrivals = new List<Pawn>();
            }
        }

        private void EnforceCustodyLogic()
        {
            if (pendingArrivals == null || pendingArrivals.Count == 0)
            {
                return;
            }

            for (int i = pendingArrivals.Count - 1; i >= 0; i--)
            {
                Pawn pawn = pendingArrivals[i];
                if (pawn == null || pawn.Destroyed || pawn.Dead)
                {
                    pendingArrivals.RemoveAt(i);
                    continue;
                }

                // Accepted colonists (free or later imprisoned by you) are fully vanilla now.
                if (TravelingColonyPawnUtility.IsPlayerPawn(pawn))
                {
                    pendingArrivals.RemoveAt(i);
                    continue;
                }

                // Arrested/enslaved visitors: hand off once, then stop managing them.
                if (TravelingColonyPawnUtility.IsHeldByColony(pawn))
                {
                    TravelingColonyPawnUtility.ReleaseFromVisitorControl(pawn);
                    pendingArrivals.RemoveAt(i);
                }
            }
        }

        private void ScheduleNext()
        {
            // Any duration from exactly 2 days through exactly 6 days (not only whole days).
            int minTicks = MinIntervalDays * TicksPerDay;
            int maxTicks = MaxIntervalDays * TicksPerDay;
            int waitTicks = Rand.RangeInclusive(minTicks, maxTicks);
            nextEventTick = Find.TickManager.TicksGame + waitTicks;
        }

        private static void TryFireIncident()
        {
            Map map = Find.AnyPlayerHomeMap;
            if (map == null)
            {
                return;
            }

            IncidentDef incident = DefDatabase<IncidentDef>.GetNamedSilentFail("TravelingColonyJoins");
            if (incident == null)
            {
                Log.Warning("[TravelingColonies] IncidentDef TravelingColonyJoins not found.");
                return;
            }

            try
            {
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(incident.category, map);
                parms.forced = true;
                if (!incident.Worker.CanFireNow(parms))
                {
                    return;
                }

                bool ok = incident.Worker.TryExecute(parms);
                if (!ok)
                {
                    Log.Warning("[TravelingColonies] Arrival event failed to execute (will try again next interval).");
                }
            }
            catch (System.Exception e)
            {
                Log.Error("[TravelingColonies] Arrival event threw an exception:\n" + e);
            }
        }
    }
}
