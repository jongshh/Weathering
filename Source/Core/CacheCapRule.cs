namespace Weathering.Core
{
    internal static class CacheCapRule
    {
        internal const int SmallMb = 128, MiddleMb = 512, LargeMb = 1024;
        internal const long MiddleFrom = 10L * 1024 * 1024 * 1024, LargeFrom = 50L * 1024 * 1024 * 1024;

        internal static int CapMb(long freeBytes)
        {
            if (freeBytes >= LargeFrom) return LargeMb;
            if (freeBytes >= MiddleFrom) return MiddleMb;
            return SmallMb;
        }

        internal const int DefaultMb = 512, LeastMb = 64, MostMb = 8192;

        internal static int Clamp(int mb)
        {
            return mb < LeastMb ? LeastMb : mb > MostMb ? MostMb : mb;
        }
    }
}
