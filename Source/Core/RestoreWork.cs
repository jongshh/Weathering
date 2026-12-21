namespace Weathering.Core
{
    internal static class RestoreWork
    {
        internal const float Full = 180f;
        internal const float Least = 35f;

        internal static float For(byte drawn)
        {
            if (drawn == 0) return Full;
            return Least + (Full - Least) * drawn / 255f;
        }
    }
}
