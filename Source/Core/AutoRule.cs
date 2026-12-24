namespace Weathering.Core
{
    internal static class AutoRule
    {
        internal const float Least = 0f, Most = 1f, Default = 0f;
        internal const int MostWaiting = 60;
        internal const int PerFrame = 25;

        internal const int AfterFailureTicks = 2500, MostFailures = 5;

        internal static byte Weighed(Amounts amounts)
        {
            byte most = amounts.moss;
            if (amounts.grime > most) most = amounts.grime;
            if (amounts.rust > most) most = amounts.rust;
            if (amounts.dust > most) most = amounts.dust;
            if (amounts.ivy > most) most = amounts.ivy;
            return most;
        }

        internal static byte Weighed(Amounts amounts, bool ivyStays)
        {
            if (ivyStays) amounts.ivy = 0;
            return Weighed(amounts);
        }

        internal static byte Drawn(Amounts amounts, bool ivyStays)
        {
            if (ivyStays) amounts.ivy = 0;
            return amounts.Most;
        }

        internal static bool Due(Amounts amounts, float threshold)
        {
            return Due(Weighed(amounts), threshold);
        }

        internal static bool Due(byte most, float threshold)
        {
            if (most < Channel.MinVisible) return false;
            float share = !(threshold > Least) ? Least : threshold > Most ? Most : threshold;
            return most >= Amounts.FromUnit(share);
        }
    }
}
