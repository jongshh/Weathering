using System;

namespace Weathering.Core
{
    internal static class DistanceField
    {
        internal const float Far = 1e6f;
        private const float Diagonal = 1.41421356f;

        internal static float[] Compute(bool[] outside, int width, int height)
        {
            var d = Scratch.Floats(width * height);
            for (int i = 0; i < d.Length; i++) d[i] = outside[i] ? 0f : Far;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    float v = d[i];
                    if (v == 0f) continue;
                    if (x > 0) v = Math.Min(v, d[i - 1] + 1f);
                    if (y > 0)
                    {
                        v = Math.Min(v, d[i - width] + 1f);
                        if (x > 0) v = Math.Min(v, d[i - width - 1] + Diagonal);
                        if (x < width - 1) v = Math.Min(v, d[i - width + 1] + Diagonal);
                    }
                    d[i] = v;
                }
            }

            for (int y = height - 1; y >= 0; y--)
            {
                for (int x = width - 1; x >= 0; x--)
                {
                    int i = y * width + x;
                    float v = d[i];
                    if (v == 0f) continue;
                    if (x < width - 1) v = Math.Min(v, d[i + 1] + 1f);
                    if (y < height - 1)
                    {
                        v = Math.Min(v, d[i + width] + 1f);
                        if (x < width - 1) v = Math.Min(v, d[i + width + 1] + Diagonal);
                        if (x > 0) v = Math.Min(v, d[i + width - 1] + Diagonal);
                    }
                    d[i] = v;
                }
            }
            return d;
        }
    }
}
