namespace Weathering.Core
{
    internal static class AutoRule
    {
        internal const float Least = 0.1f, Most = 1f, Default = 0.5f;
        internal const int MostWaiting = 60;
        internal const int PerFrame = 25;

        internal static bool Due(Amounts amounts, float threshold)
        {
            int most = amounts.moss;
            if (amounts.grime > most) most = amounts.grime;
            if (amounts.rust > most) most = amounts.rust;
            if (amounts.dust > most) most = amounts.dust;
            if (most < Channel.MinVisible) return false;
            float share = !(threshold > Least) ? Least : threshold > Most ? Most : threshold;
            return most >= Amounts.FromUnit(share);
        }
    }
}
