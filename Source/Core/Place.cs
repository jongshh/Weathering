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
        Porch = 1,
        IndoorSoil = 2,
        Indoor = 3,
    }

    internal static class Places
    {
        internal const int Count = 4;

        internal static bool Outdoors(Place place) { return place == Place.Sky || place == Place.Porch; }

        internal static int Key(int thingId, Place place)
        {
            return unchecked(thingId * 4 + (int)place);
        }
    }
}
