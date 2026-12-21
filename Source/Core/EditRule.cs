using System;

namespace Weathering.Core
{
    internal sealed class Edit
    {
        internal const int Channels = 6;

        internal readonly short[] shift = new short[Channels];
        internal readonly byte[] low = new byte[Channels];
        internal readonly byte[] high = { 255, 255, 255, 255, 255, 255 };
        internal int ageShift;
        internal int ageLow;
        internal int ageTick = int.MinValue;

        internal bool ChannelsTouched
        {
            get
            {
                for (int c = 0; c < Channels; c++)
                    if (shift[c] != 0 || low[c] != 0 || high[c] != 255) return true;
                return false;
            }
        }

        internal bool AgeTouched { get { return ageShift != 0 || ageLow != 0; } }

        internal bool Untouched { get { return !ChannelsTouched && !AgeTouched; } }
    }

    internal static class EditRule
    {
        internal const int All = -1;
        internal const int Moss = 0, Grime = 1, Soot = 2, Rust = 3, Dust = 4, Ivy = 5;

        internal const int MostAgeTicks = 6000 * Schedule.TicksPerDay;

        internal static int Step(int percent)
        {
            if (percent > 100) percent = 100;
            if (percent < -100) percent = -100;
            int size = (int)(Math.Abs(percent) * 2.55f + 0.5f);
            return percent < 0 ? -size : size;
        }

        internal static void Take(Edit edit, int channel, int step)
        {
            for (int c = 0; c < Edit.Channels; c++)
            {
                if (channel != All && c != channel) continue;
                int shift = edit.shift[c] + step;
                if (shift > 1020) shift = 1020;
                if (shift < -1020) shift = -1020;
                edit.shift[c] = (short)shift;
                edit.low[c] = Cut(edit.low[c] + step);
                edit.high[c] = Cut(edit.high[c] + step);
            }
        }

        internal static void TakeAge(Edit edit, int ticks, int now = int.MinValue)
        {
            if (now != int.MinValue) edit.ageTick = now;
            long shift = (long)edit.ageShift + ticks;
            if (shift > MostAgeTicks) shift = MostAgeTicks;
            if (shift < -MostAgeTicks) shift = -MostAgeTicks;
            long low = (long)edit.ageLow + ticks;
            if (low < 0) low = 0;
            if (low > MostAgeTicks) low = MostAgeTicks;
            edit.ageShift = (int)shift;
            edit.ageLow = (int)low;
        }

        internal static byte Apply(byte natural, Edit edit, int channel)
        {
            int value = natural + edit.shift[channel];
            if (value < edit.low[channel]) value = edit.low[channel];
            if (value > edit.high[channel]) value = edit.high[channel];
            return (byte)value;
        }

        internal static Amounts Apply(Amounts natural, Edit edit)
        {
            return new Amounts(
                Apply(natural.moss, edit, Moss),
                Apply(natural.grime, edit, Grime),
                Apply(natural.soot, edit, Soot),
                Apply(natural.rust, edit, Rust),
                Apply(natural.dust, edit, Dust),
                Apply(natural.ivy, edit, Ivy));
        }

        internal static float AgeDays(float natural, Edit edit)
        {
            float age = natural + edit.ageShift / (float)Schedule.TicksPerDay;
            float low = edit.ageLow / (float)Schedule.TicksPerDay;
            return age > low ? age : low;
        }

        internal static Amounts Switched(Amounts amounts, Tuning tuning)
        {
            if (!tuning.enabled) return default(Amounts);
            if (!tuning.moss) amounts.moss = 0;
            if (!tuning.grime) amounts.grime = 0;
            if (!tuning.soot) amounts.soot = 0;
            if (!tuning.rust) amounts.rust = 0;
            if (!tuning.dust) amounts.dust = 0;
            if (!tuning.ivy) amounts.ivy = 0;
            return amounts;
        }

        private static byte Cut(int value)
        {
            return (byte)(value < 0 ? 0 : value > 255 ? 255 : value);
        }
    }
}
