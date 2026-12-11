using System;
using System.Collections.Generic;
using Verse;

namespace Weathering.Upkeep
{
    internal sealed class GameComponent_WeatheringUpkeep : GameComponent
    {
        private readonly Game game;
        private Dictionary<int, int> inFlight = new Dictionary<int, int>();
        private List<IntVec3> zoneInFlight = new List<IntVec3>();
        private HashSet<int> startOwned = new HashSet<int>();
        private bool startNoted;
        private static GameComponent_WeatheringUpkeep last;

        public GameComponent_WeatheringUpkeep(Game game)
        {
            this.game = game;
            JobDriver_RestoreAppearance.Forget();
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

        internal List<IntVec3> ZoneInFlight
        {
            get { return zoneInFlight; }
        }

        internal HashSet<int> StartOwned
        {
            get { return startOwned; }
        }

        internal bool StartNoted
        {
            get { return startNoted; }
        }

        internal static int OwnedAtStart(Building building)
        {
            GameComponent_WeatheringUpkeep component = Now;
            if (component == null || !component.startNoted) return -1;
            return component.startOwned.Contains(building.thingIDNumber) ? 1 : 0;
        }

        public override void StartedNewGame()
        {
            try
            {
                var owned = new HashSet<int>();
                List<Map> maps = game.Maps;
                for (int m = 0; m < maps.Count; m++)
                {
                    List<Building> buildings = maps[m].listerBuildings.allBuildingsColonist;
                    for (int i = 0; i < buildings.Count; i++) owned.Add(buildings[i].thingIDNumber);
                }
                startOwned = owned;
                startNoted = true;
            }
            catch (Exception e)
            {
                Log.Error("[Weathering] Noting what the player owns at the start of the game failed: " + e);
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref inFlight, "inFlight", LookMode.Value, LookMode.Value);
            if (Scribe.mode != LoadSaveMode.Saving && inFlight == null) inFlight = new Dictionary<int, int>();
            if (Scribe.mode != LoadSaveMode.Saving || zoneInFlight.Count > 0) Scribe_Collections.Look(ref zoneInFlight, "zoneInFlight", LookMode.Value);
            if (Scribe.mode != LoadSaveMode.Saving && zoneInFlight == null) zoneInFlight = new List<IntVec3>();
            Scribe_Values.Look(ref startNoted, "startNoted", false);
            if (Scribe.mode != LoadSaveMode.Saving || startOwned.Count > 0) Scribe_Collections.Look(ref startOwned, "startOwned", LookMode.Value);
            if (Scribe.mode != LoadSaveMode.Saving && startOwned == null) startOwned = new HashSet<int>();
        }
    }
}
