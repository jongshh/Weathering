namespace Weathering.Core
{
    internal static class PlaceRule
    {
        internal static bool AllOn(Tuning tuning)
        {
            return tuning.placeSky && tuning.placeIndoor && tuning.placeSpace && tuning.placeUnderground && tuning.playerOwned;
        }

        internal static bool Allowed(Place place, bool airless, bool underground, Tuning tuning)
        {
            if (Places.Outdoors(place) ? !tuning.placeSky : !tuning.placeIndoor) return false;
            if (airless && !tuning.placeSpace) return false;
            if (underground && !tuning.placeUnderground) return false;
            return true;
        }

        internal static bool Owned(Owner owner, Tuning tuning)
        {
            return owner != Owner.Player || tuning.playerOwned;
        }
    }
}
