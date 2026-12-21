using System.Diagnostics;

namespace Weathering.Core
{
    internal abstract class MeterSink
    {
        internal abstract void Begin(int what);
        internal abstract void End(int what, long ticks);
        internal abstract void Frame(float frameSeconds, long modTicks, int bakes);
        internal abstract void LapStart();
        internal abstract void Lap(int part, long ticks);
        internal abstract void Deferred();
    }

    internal static class Meter
    {
        internal const int Bake = 0;
        internal const int Collect = 1;
        internal const int Rebuild = 2;
        internal const int Draw = 3;
        internal const int Search = 4;
        internal const int Cache = 5;
        internal const int Pump = 6;
        internal const int Auto = 7;
        internal const int Use = 8;
        internal const int Past = 9;
        internal const int Count = 10;

        internal const int PartScan = 0, PartSoot = 1, PartObjects = 2, PartWalls = 3, PartFloors = 4, PartFinalize = 5;
        internal const int PartRetire = 6, PartPage = 7, PartSettle = 8, PartUpload = 9, PartRead = 10, PartApply = 11, PartCount = 12;

        internal const double BakeBudgetMs = 0.8;

        internal static MeterSink Sink;

        private static readonly long[] began = new long[Count];

        private static long frameTicks;
        private static long frameBakeTicks;
        private static int frameBakes;
        private static double bakeAverageMs = 0.25;

        internal static long Now()
        {
            return Stopwatch.GetTimestamp();
        }

        internal static double Ms(long ticks)
        {
            return ticks * 1000.0 / Stopwatch.Frequency;
        }

        internal static void Begin(int what)
        {
            began[what] = Stopwatch.GetTimestamp();
            MeterSink sink = Sink;
            if (sink != null) sink.Begin(what);
        }

        internal static void End(int what)
        {
            long spent = Stopwatch.GetTimestamp() - began[what];
            frameTicks += spent;
            if (what == Bake)
            {
                frameBakeTicks += spent;
                frameBakes++;
                bakeAverageMs += (Ms(spent) - bakeAverageMs) * 0.1;
            }
            MeterSink sink = Sink;
            if (sink != null) sink.End(what, spent);
        }

        internal static long LapStart()
        {
            MeterSink sink = Sink;
            if (sink == null) return 0L;
            sink.LapStart();
            return Stopwatch.GetTimestamp();
        }

        internal static long Lap(int part, long since)
        {
            MeterSink sink = Sink;
            if (sink == null) return 0L;
            long now = Stopwatch.GetTimestamp();
            sink.Lap(part, now - since);
            return now;
        }

        internal static double FrameMs
        {
            get { return Ms(frameTicks); }
        }

        internal const int ForStill = 1, ForCache = 2;
        private static int reserved, seen;

        internal static bool Reserved
        {
            get { return reserved != 0; }
        }

        internal static bool ReservedFor(int who)
        {
            return (reserved & who) != 0;
        }

        internal static void Reserve(int who)
        {
            reserved |= who;
            seen &= ~who;
        }

        internal static bool TakeReservation(int who)
        {
            bool was = (reserved & who) != 0;
            reserved &= ~who;
            seen &= ~who;
            return was;
        }

        internal static bool BakeBudgetSpent
        {
            get { return frameBakes > 0 && Ms(frameBakeTicks) >= BakeBudgetMs; }
        }

        internal static int BakesPerFrame
        {
            get
            {
                double each = bakeAverageMs > 0.01 ? bakeAverageMs : 0.01;
                int count = (int)(BakeBudgetMs / each);
                return count < 1 ? 1 : (count > 16 ? 16 : count);
            }
        }

        internal static void NoteDeferred()
        {
            MeterSink sink = Sink;
            if (sink != null) sink.Deferred();
        }

        internal static void Restart()
        {
            frameTicks = 0;
            frameBakeTicks = 0;
            frameBakes = 0;
        }

        internal static void NextFrame(float frameSeconds)
        {
            MeterSink sink = Sink;
            if (sink != null) sink.Frame(frameSeconds, frameTicks, frameBakes);
            frameTicks = 0;
            frameBakeTicks = 0;
            frameBakes = 0;
            reserved &= ~seen;
            seen = reserved;
        }
    }
}
