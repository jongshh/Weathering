using System;

namespace Weathering.Core
{
    internal static class PrepRule
    {
        internal const int PlayWorkers = 2;
        internal const int MostWorkers = 8;
        internal const int KeptMb = 8192;
        internal const int WorkerMb = 512;

        internal const double StepMs = 25.0;
        internal const double GapTimes = 4.0;
        internal const double LongestStepMs = 250.0;

        internal static double StepFor(double gapMs)
        {
            if (!(gapMs > 0)) return StepMs;
            double step = gapMs * GapTimes;
            return step < StepMs ? StepMs : step > LongestStepMs ? LongestStepMs : step;
        }

        internal const double MostSeconds = 60.0;

        internal static int Workers(int cores, int systemMb)
        {
            int byCores = cores - 1;
            int byMemory = systemMb > KeptMb ? PlayWorkers + (systemMb - KeptMb) / WorkerMb : PlayWorkers;
            int workers = Math.Min(byCores, byMemory);
            return workers < PlayWorkers ? PlayWorkers : workers > MostWorkers ? MostWorkers : workers;
        }
    }
}
