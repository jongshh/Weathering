namespace Weathering.Core
{
    internal static class UseRule
    {
        internal const int PollTicks = 250;
        internal const int MostTicks = 500;
        internal const int Gain = 8;

        internal static bool Due(int now, int last)
        {
            return last < 0 || now < last || now - last >= PollTicks;
        }

        internal static int Counted(int now, int last)
        {
            if (last < 0 || now <= last) return 0;
            int passed = now - last;
            return passed > MostTicks ? MostTicks : passed;
        }

        internal static int Advance(int from, int now, int used)
        {
            if (used <= 0 || from >= now) return from;
            long to = (long)from + (long)used * Gain;
            return to > now ? now : (int)to;
        }
    }
}
