namespace Weathering.Core
{
    internal static class AgeRule
    {
        internal static bool LooseWithMap(int tick, int generationTick, int id, int generatedUpTo)
        {
            if (tick < 0) return true;
            if (tick > generationTick) return false;
            return generatedUpTo < 0 || id <= generatedUpTo;
        }

        internal static bool LooseAged(Owner owner)
        {
            return owner != Owner.Faction;
        }

        internal static bool FreshStart(bool option, bool ownedAtStart, bool withMap, bool shipped, int generationTick, int window)
        {
            return option && ownedAtStart && withMap && (shipped || generationTick <= window);
        }

        internal static bool OwnedAtStart(int noted, bool playersNow)
        {
            return playersNow && noted != 0;
        }

        internal static float StartShare(bool option, float scenario)
        {
            if (option) return 0f;
            if (scenario < 0f || scenario >= 1f) return 1f;
            return scenario;
        }

        internal static int FreshTick(bool shipped, int generationTick)
        {
            return shipped || generationTick < 0 ? 0 : generationTick;
        }

        internal static bool WithMap(int spawnTick, int generationTick, int id, int generatedUpTo, bool players, int window)
        {
            if (spawnTick > generationTick + window) return false;
            if (spawnTick <= generationTick && (generatedUpTo < 0 || id <= generatedUpTo)) return true;
            if (players) return false;
            if (spawnTick > generationTick && generatedUpTo >= 0 && id <= generatedUpTo) return false;
            return true;
        }
    }
}
