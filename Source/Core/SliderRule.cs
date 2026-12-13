using System;

namespace Weathering.Core
{
    internal static class SliderRule
    {
        internal static float At(float x, float left, float width, float min, float max)
        {
            if (!(width > 0f) || !(max > min)) return min;
            float value = (x - left) / width * (max - min) + min;
            if (!(value > min)) return min;
            return value > max ? max : value;
        }

        internal static float Snap(float value, float step)
        {
            if (!(step > 0f)) return value;
            return (int)Math.Round((double)(value / step)) * step;
        }

        internal static float Share(float value, float min, float max)
        {
            if (!(max > min) || !(value > min)) return 0f;
            return value >= max ? 1f : (value - min) / (max - min);
        }

        internal static int Nearest(int[] choices, int value)
        {
            int best = -1;
            long least = long.MaxValue;
            for (int i = 0; i < choices.Length; i++)
            {
                long apart = Math.Abs((long)choices[i] - value);
                if (apart < least)
                {
                    least = apart;
                    best = i;
                }
            }
            return best;
        }
    }
}
