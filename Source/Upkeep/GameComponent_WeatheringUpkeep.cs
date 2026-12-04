using System.Collections.Generic;
using Verse;

namespace Weathering.Upkeep
{
    internal sealed class GameComponent_WeatheringUpkeep : GameComponent
    {
        private readonly Game game;
        private Dictionary<int, int> inFlight = new Dictionary<int, int>();
        private static GameComponent_WeatheringUpkeep last;

        public GameComponent_WeatheringUpkeep(Game game)
        {
            this.game = game;
        }

        internal static GameComponent_WeatheringUpkeep Now
        {
            get
            {
                Game current = Current.Game;
                if (current == null) return null;
                GameComponent_WeatheringUpkeep known = last;
                if (known != null && known.game == current) return known;
                known = current.GetComponent<GameComponent_WeatheringUpkeep>();
                last = known;
                return known;
            }
        }

        internal Dictionary<int, int> InFlight
        {
            get { return inFlight; }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref inFlight, "inFlight", LookMode.Value, LookMode.Value);
            if (Scribe.mode != LoadSaveMode.Saving && inFlight == null) inFlight = new Dictionary<int, int>();
        }
    }
}
