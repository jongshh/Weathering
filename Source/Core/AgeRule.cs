namespace Weathering.Core
{
    internal static class AgeRule
    {
        internal static bool WithMap(int spawnTick, int generationTick, int id, int generatedUpTo, bool players, int window)
        {
            if (spawnTick > generationTick + window) return false;
            if (spawnTick <= generationTick && (generatedUpTo < 0 || id <= generatedUpTo)) return true;
            return !players;
        }
    }
}
