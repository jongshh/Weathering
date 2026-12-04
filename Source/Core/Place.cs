namespace Weathering.Core
{
    internal enum Owner : byte
    {
        Ruin = 0,
        Player = 1,
        Faction = 2,
    }

    internal enum Place : byte
    {
        Sky = 0,
        IndoorSoil = 1,
        Indoor = 2,
    }

    internal static class Places
    {
        internal const int Count = 3;

        internal static int Key(int thingId, Place place)
        {
            return unchecked(thingId * 4 + (int)place);
        }
    }
}
