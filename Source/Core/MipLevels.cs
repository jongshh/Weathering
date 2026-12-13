using System;
using System.Collections.Generic;

namespace Weathering.Core
{
    internal static class MipLevels
    {
        internal static byte[][] Build(byte[] rgba, int width, int height)
        {
            var levels = new List<byte[]>();
            byte[] from = rgba;
            int w = width, h = height;
            while (w > 1 || h > 1)
            {
                int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
                var to = new byte[nw * nh * 4];
                for (int y = 0; y < nh; y++)
                {
                    int y0 = Math.Min(h - 1, y * 2), y1 = Math.Min(h - 1, y * 2 + 1);
                    for (int x = 0; x < nw; x++)
                    {
                        int x0 = Math.Min(w - 1, x * 2), x1 = Math.Min(w - 1, x * 2 + 1);
                        int a = (y0 * w + x0) * 4, b = (y0 * w + x1) * 4, c = (y1 * w + x0) * 4, d = (y1 * w + x1) * 4;
                        int o = (y * nw + x) * 4;
                        for (int k = 0; k < 4; k++) to[o + k] = (byte)((from[a + k] + from[b + k] + from[c + k] + from[d + k] + 2) >> 2);
                    }
                }
                levels.Add(to);
                from = to;
                w = nw;
                h = nh;
            }
            return levels.ToArray();
        }
    }
}
