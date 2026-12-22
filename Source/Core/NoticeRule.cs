namespace Weathering.Core
{
    internal static class NoticeRule
    {
        internal const int Now = 1;

        internal const int Generation = 1;

        internal const int StartTicks = 15 * 60000;

        internal static bool PlayedBefore(bool settingsFile, bool cacheFolder)
        {
            return settingsFile || cacheFolder;
        }

        internal static int SeenAtStart(bool playedBefore, int seen)
        {
            return playedBefore || seen > Now ? seen : Now;
        }

        internal static bool Due(int seen)
        {
            return seen < Now;
        }

        internal static bool Writes(bool settingsFile, bool read, int generation)
        {
            return settingsFile ? read && generation < Generation : true;
        }

        internal static bool AsksStart(bool firstTime, int ticks, bool ownsBuildings)
        {
            return firstTime && ticks >= StartTicks && ownsBuildings;
        }
    }
}
