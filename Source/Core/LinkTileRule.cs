using System;

namespace Weathering.Core
{
    internal static class LinkTileRule
    {
        private const float BandFrom = 0.03f, BandTo = 0.15f, Enough = 0.6f;
        private const byte Opaque = 128;

        internal static int Sides(ulong reached, int links)
        {
            return (int)((reached >> ((links & 15) * 4)) & 15UL);
        }

        internal static ulong Reached(byte[] rgba, int width, int height)
        {
            int tileW = width / 4, tileH = height / 4;
            int rimW = tileW / 8, rimH = tileH / 8;
            int cellW = tileW - 2 * rimW, cellH = tileH - 2 * rimH;
            ulong sides = 0;
            for (int tile = 0; tile < 16; tile++)
            {
                int x0 = (tile % 4) * tileW + rimW, y0 = (tile / 4) * tileH + rimH;
                for (int side = 0; side < 4; side++)
                {
                    bool vertical = side == 0 || side == 2;
                    int deep = vertical ? cellH : cellW, along = vertical ? cellW : cellH;
                    int from = Math.Max(1, (int)(deep * BandFrom)), to = Math.Max(from + 1, (int)(deep * BandTo));
                    int seen = 0, filled = 0;
                    for (int d = from; d < to; d++)
                    {
                        for (int a = 0; a < along; a++)
                        {
                            int x, y;
                            if (side == 0) { x = x0 + a; y = y0 + cellH - 1 - d; }
                            else if (side == 2) { x = x0 + a; y = y0 + d; }
                            else if (side == 1) { x = x0 + cellW - 1 - d; y = y0 + a; }
                            else { x = x0 + d; y = y0 + a; }
                            seen++;
                            if (rgba[(y * width + x) * 4 + 3] >= Opaque) filled++;
                        }
                    }
                    if (seen > 0 && filled >= seen * Enough) sides |= 1UL << (tile * 4 + side);
                }
            }
            return sides;
        }
    }
}
