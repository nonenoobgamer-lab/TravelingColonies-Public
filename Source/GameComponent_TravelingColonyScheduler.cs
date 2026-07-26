using RimWorld;
using Verse;

namespace TravelingColonies
{
    /// <summary>
    /// Fires the traveling colony join incident every 2–6 in-game days.
    /// Auto-discovered by RimWorld via the Game constructor.
    /// </summary>
    public class GameComponent_TravelingColonyScheduler : GameComponent
    {
        public const int MinIntervalDays = 2;
        public const int MaxIntervalDays = 6;
        public const int TicksPerDay = 60000;

        private int nextEventTick;

        // RimWorld FillComponents passes Game; base GameComponent is parameterless in 1.6.
        public GameComponent_TravelingColonyScheduler(Game game)
        {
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
        }

        public override void GameComponentTick()
        {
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
        }

        private void ScheduleNext()
        {
            int days = Rand.RangeInclusive(MinIntervalDays, MaxIntervalDays);
            nextEventTick = Find.TickManager.TicksGame + (days * TicksPerDay);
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

            IncidentParms parms = StorytellerUtility.DefaultParmsNow(incident.category, map);
            parms.forced = true;
            incident.Worker.TryExecute(parms);
        }
    }
}
