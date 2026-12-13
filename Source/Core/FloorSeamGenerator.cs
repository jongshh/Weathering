using System;

namespace Weathering.Core
{
    internal static class FloorSeamGenerator
    {
        internal const int Version = 1;

        internal const int CellsPerPicture = 16;
        internal const int MostSide = 1024;
        internal const float Around = 0.22f, Darker = 0.08f;
        internal const float Reach = 0.55f;
        internal const float LeastStep = 5f;
        internal const float LeastShare = 0.004f, MostShare = 0.45f;
        internal const byte SeamToneDark = 172, SeamToneLight = 204;
        internal const float SeamFirst = 0.08f, SeamLast = 0.95f;

        internal static void SizeOf(int width, int height, out int w, out int h)
        {
            int factor = 1;
            while (Math.Max(width, height) / factor > MostSide) factor *= 2;
            w = Math.Max(1, width / factor);
            h = Math.Max(1, height / factor);
        }

        internal static MapImage Generate(MapImage source, out bool seams)
        {
            seams = false;
            int w, h;
            SizeOf(source.Width, source.Height, out w, out h);
            int factor = source.Width / w;
            if (factor < 1) factor = 1;
            float ppc = w / (float)CellsPerPicture;
            if (!(ppc >= 8f) || h < 8 * CellsPerPicture || w * factor > source.Width || h * factor > source.Height) return Blank(Math.Min(w, 4), Math.Min(h, 4));

            float[] light = Light(source, w, h, factor);
            bool[] dark = Dark(light, w, h, ppc);
            Scratch.Give(light);
            int count = 0;
            for (int i = 0; i < dark.Length; i++) if (dark[i]) count++;
            float share = count / (float)dark.Length;
            if (share < LeastShare || share > MostShare) return Blank(4, 4);
            seams = true;
            return FromMask(dark, w, h, ppc, count, Reach);
        }

        internal const int PlainVersion = 1;
        internal const int PlainSide = 1024;
        internal const float PlainReach = 1.0f;

        internal static MapImage Plain()
        {
            int w = PlainSide, h = PlainSide;
            float ppc = w / (float)CellsPerPicture;
            bool[] dark = PlainMask(w, h, ppc);
            int count = 0;
            for (int i = 0; i < dark.Length; i++) if (dark[i]) count++;
            return FromMask(dark, w, h, ppc, count, PlainReach);
        }

        private static bool[] PlainMask(int w, int h, float ppc)
        {
            const int saltLine = 4177, saltFine = 9343, saltGate = 2609, saltGroup = 6131, saltPit = 811;
            var band = Scratch.Bytes(w * h);
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float n = 0.62f * Ring(u, v, 5, saltLine) + 0.38f * Ring(u, v, 13, saltFine);
                    band[y * w + x] = (byte)(n * PlainBands);
                }
            }
            var dark = Scratch.Bools(w * h);
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    byte own = band[i];
                    if (band[y * w + Wrap(x + 1, w)] == own && band[Wrap(y + 1, h) * w + x] == own && band[Wrap(y + 1, h) * w + Wrap(x + 1, w)] == own) continue;
                    float u = (x + 0.5f) / w;
                    if (Ring(u, v, 11, saltGate) > PlainKept) dark[i] = true;
                }
            }
            Scratch.Give(band);
            int squares = CellsPerPicture * PlainPitsPerCell;
            float square = w / (float)squares;
            for (int gy = 0; gy < squares; gy++)
            {
                for (int gx = 0; gx < squares; gx++)
                {
                    uint hash = Hash.Mix(gx * 7919 + saltPit, gy);
                    float group = Ring((gx + 0.5f) / squares, (gy + 0.5f) / squares, 6, saltGroup);
                    if (Hash.Unit(hash) > PlainPitShare * 2f * group) continue;
                    float cx = (gx + 0.2f + 0.6f * Hash.Unit(Hash.Mix((int)hash, 1))) * square;
                    float cy = (gy + 0.2f + 0.6f * Hash.Unit(Hash.Mix((int)hash, 2))) * square;
                    float rx = ppc * (0.020f + 0.045f * Hash.Unit(Hash.Mix((int)hash, 3)));
                    float ry = rx * (0.6f + 0.8f * Hash.Unit(Hash.Mix((int)hash, 4)));
                    int reach = (int)Math.Ceiling(Math.Max(rx, ry));
                    for (int dy = -reach; dy <= reach; dy++)
                    {
                        for (int dx = -reach; dx <= reach; dx++)
                        {
                            float px = (int)cx + dx + 0.5f - cx, py = (int)cy + dy + 0.5f - cy;
                            if (px * px / (rx * rx) + py * py / (ry * ry) > 1f) continue;
                            dark[Wrap((int)cy + dy, h) * w + Wrap((int)cx + dx, w)] = true;
                        }
                    }
                }
            }
            return dark;
        }

        private const int PlainBands = 5;
        private const float PlainKept = 0.56f;
        private const int PlainPitsPerCell = 2;
        private const float PlainPitShare = 0.30f;

        private static MapImage FromMask(bool[] dark, int w, int h, float ppc, int count, float reach)
        {
            int margin = (int)Math.Ceiling(ppc);
            int pw = w + 2 * margin, ph = h + 2 * margin;
            var padded = new MapImage(pw, ph, Scratch.Bytes(pw * ph * 4));
            for (int y = 0; y < ph; y++)
            {
                int sy = Wrap(y - margin, h);
                for (int x = 0; x < pw; x++)
                {
                    int o = padded.Offset(x, y);
                    padded.Rgba[o] = 128;
                    padded.Rgba[o + 1] = 128;
                    padded.Rgba[o + 2] = 128;
                    padded.Rgba[o + 3] = dark[sy * w + Wrap(x - margin, w)] ? (byte)0 : (byte)255;
                }
            }
            MapImage made = OutlineMapGenerator.Generate(padded, AtlasLayout.Single, ppc, false, reach, 0, true);
            Scratch.Give(padded.Rgba);

            int near = Math.Max(1, margin / 4);
            var map = new MapImage(w, h, Scratch.Bytes(w * h * 4));
            var order = Scratch.Bytes(w * h);
            var tone = Scratch.Bytes(w * h);
            for (int y = 0; y < h; y++)
            {
                int yOther = y < near ? y + h : y >= h - near ? y - h : int.MinValue;
                for (int x = 0; x < w; x++)
                {
                    int xOther = x < near ? x + w : x >= w - near ? x - w : int.MinValue;
                    int o = made.Offset(margin + x, margin + y);
                    byte r = made.Rgba[o], a = made.Rgba[o + 3];
                    if (xOther != int.MinValue) Earlier(made, margin + xOther, margin + y, ref r, ref a);
                    if (yOther != int.MinValue) Earlier(made, margin + x, margin + yOther, ref r, ref a);
                    if (xOther != int.MinValue && yOther != int.MinValue) Earlier(made, margin + xOther, margin + yOther, ref r, ref a);
                    order[y * w + x] = r;
                    tone[y * w + x] = a;
                }
            }

            Scratch.Give(made.Rgba);
            Fill(order, dark, w, h, Math.Max(2, (int)Math.Ceiling(0.12f * ppc)));
            int salt = (int)(Hash.Mix(count * 31 + w, h * 7919 + 91) & 0x3FFFFF);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, o = map.Offset(x, y);
                    byte r = order[i], a = tone[i];
                    if (dark[i])
                    {
                        float slow = Ring(x / (float)w, y / (float)h, 12, salt);
                        float fine = Ring(x / (float)w, y / (float)h, 56, salt + 7);
                        float own = SeamFirst + (SeamLast - SeamFirst) * Math.Min(1f, Math.Max(0f, slow + 0.30f * (fine - 0.5f)));
                        int beside = r == OutlineMapGenerator.Never ? 255 : Math.Max(0, r - 8);
                        r = (byte)Math.Min(beside, (int)(own * 254f + 0.5f));
                        a = (byte)(SeamToneDark + (int)((SeamToneLight - SeamToneDark) * Math.Min(1f, Math.Max(0f, 0.5f + 1.2f * (fine - 0.5f))) + 0.5f));
                    }
                    map.Rgba[o] = r;
                    map.Rgba[o + 1] = OutlineMapGenerator.Never;
                    map.Rgba[o + 2] = OutlineMapGenerator.Neither;
                    map.Rgba[o + 3] = a;
                }
            }
            return map;
        }

        internal static bool HasSeams(MapImage map)
        {
            byte[] rgba = map.Rgba;
            for (int i = 0; i < rgba.Length; i += 4) if (rgba[i] != OutlineMapGenerator.Never) return true;
            return false;
        }

        private static MapImage Blank(int w, int h)
        {
            var map = new MapImage(Math.Max(1, w), Math.Max(1, h));
            for (int i = 0; i < map.Rgba.Length; i += 4)
            {
                map.Rgba[i] = OutlineMapGenerator.Never;
                map.Rgba[i + 1] = OutlineMapGenerator.Never;
                map.Rgba[i + 2] = OutlineMapGenerator.Neither;
                map.Rgba[i + 3] = OutlineMapGenerator.SandNever;
            }
            return map;
        }

        private static void Earlier(MapImage made, int x, int y, ref byte r, ref byte a)
        {
            int o = made.Offset(x, y);
            if (made.Rgba[o] >= r) return;
            r = made.Rgba[o];
            a = made.Rgba[o + 3];
        }

        private static float[] Light(MapImage source, int w, int h, int factor)
        {
            var light = Scratch.Floats(w * h);
            float each = 1f / (factor * factor);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f;
                    for (int dy = 0; dy < factor; dy++)
                    {
                        for (int dx = 0; dx < factor; dx++)
                        {
                            int o = source.Offset(x * factor + dx, y * factor + dy);
                            sum += 0.299f * source.Rgba[o] + 0.587f * source.Rgba[o + 1] + 0.114f * source.Rgba[o + 2];
                        }
                    }
                    light[y * w + x] = sum * each;
                }
            }
            return light;
        }

        private static float[] Box(float[] values, int w, int h, int radius)
        {
            var rows = Scratch.Floats(w * h);
            for (int y = 0; y < h; y++)
            {
                float sum = 0f;
                for (int x = -radius; x <= radius; x++) sum += values[y * w + Wrap(x, w)];
                for (int x = 0; x < w; x++)
                {
                    rows[y * w + x] = sum;
                    sum += values[y * w + Wrap(x + radius + 1, w)] - values[y * w + Wrap(x - radius, w)];
                }
            }
            var sums = Scratch.Floats(w * h);
            for (int x = 0; x < w; x++)
            {
                float sum = 0f;
                for (int y = -radius; y <= radius; y++) sum += rows[Wrap(y, h) * w + x];
                for (int y = 0; y < h; y++)
                {
                    sums[y * w + x] = sum;
                    sum += rows[Wrap(y + radius + 1, h) * w + x] - rows[Wrap(y - radius, h) * w + x];
                }
            }
            Scratch.Give(rows);
            return sums;
        }

        private static bool[] Dark(float[] raw, int w, int h, float ppc)
        {
            float[] light = Box(raw, w, h, 1);
            for (int i = 0; i < light.Length; i++) light[i] *= 1f / 9f;
            int radius = Math.Max(2, (int)(Around * ppc + 0.5f));
            int span = 2 * radius + 1;
            float[] mean = Box(light, w, h, radius);
            var lighter = Scratch.Floats(w * h);
            var counted = Scratch.Floats(w * h);
            float each = 1f / (span * span);
            for (int i = 0; i < light.Length; i++)
            {
                if (light[i] < mean[i] * each) continue;
                lighter[i] = light[i];
                counted[i] = 1f;
            }
            float[] before = lighter;
            lighter = Box(before, w, h, radius);
            Scratch.Give(before);
            before = counted;
            counted = Box(before, w, h, radius);
            Scratch.Give(before);
            var dark = Scratch.Bools(w * h);
            for (int i = 0; i < dark.Length; i++)
            {
                float tiles = counted[i] >= 1f ? lighter[i] / counted[i] : mean[i] * each;
                dark[i] = light[i] < tiles * (1f - Darker) && tiles - light[i] > LeastStep;
            }

            int least = Math.Max(6, (int)(0.35f * ppc));
            var seen = Scratch.Bools(w * h);
            var stack = Scratch.Ints(w * h);
            var found = Scratch.Ints(w * h);
            for (int start = 0; start < dark.Length; start++)
            {
                if (!dark[start] || seen[start]) continue;
                int top = 0, size = 0;
                stack[top++] = start;
                seen[start] = true;
                while (top > 0)
                {
                    int at = stack[--top];
                    found[size++] = at;
                    int ax = at % w, ay = at / w;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0) continue;
                            int next = Wrap(ay + dy, h) * w + Wrap(ax + dx, w);
                            if (!dark[next] || seen[next]) continue;
                            seen[next] = true;
                            stack[top++] = next;
                        }
                    }
                }
                if (size >= least) continue;
                for (int i = 0; i < size; i++) dark[found[i]] = false;
            }
            Scratch.Give(light);
            Scratch.Give(mean);
            Scratch.Give(lighter);
            Scratch.Give(counted);
            Scratch.Give(seen);
            Scratch.Give(stack);
            Scratch.Give(found);
            return dark;
        }

        private static void Fill(byte[] order, bool[] dark, int w, int h, int passes)
        {
            var known = Scratch.Bools(w * h);
            for (int i = 0; i < known.Length; i++) known[i] = !dark[i];
            var fresh = Scratch.Ints(w * h);
            var value = Scratch.Bytes(w * h);
            for (int pass = 0; pass < passes; pass++)
            {
                int count = 0;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (known[i]) continue;
                        int best = -1;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int n = Wrap(y + dy, h) * w + Wrap(x + dx, w);
                                if (known[n] && (best < 0 || order[n] < best)) best = order[n];
                            }
                        }
                        if (best < 0) continue;
                        fresh[count] = i;
                        value[count++] = (byte)best;
                    }
                }
                if (count == 0) break;
                for (int k = 0; k < count; k++)
                {
                    order[fresh[k]] = value[k];
                    known[fresh[k]] = true;
                }
            }
            for (int i = 0; i < known.Length; i++) if (!known[i]) order[i] = OutlineMapGenerator.Never;
            Scratch.Give(known);
            Scratch.Give(fresh);
            Scratch.Give(value);
        }

        private static float Ring(float u, float v, int knots, int salt)
        {
            float fx = u * knots, fy = v * knots;
            int ix = (int)Math.Floor(fx), iy = (int)Math.Floor(fy);
            float tx = fx - ix, ty = fy - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            int x0 = Wrap(ix, knots), x1 = Wrap(ix + 1, knots), y0 = Wrap(iy, knots), y1 = Wrap(iy + 1, knots);
            float a = Hash.Unit(Hash.Mix(x0 * 7919 + salt, y0));
            float b = Hash.Unit(Hash.Mix(x1 * 7919 + salt, y0));
            float c = Hash.Unit(Hash.Mix(x0 * 7919 + salt, y1));
            float d = Hash.Unit(Hash.Mix(x1 * 7919 + salt, y1));
            return a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty;
        }

        private static int Wrap(int value, int size)
        {
            int m = value % size;
            return m < 0 ? m + size : m;
        }
    }
}
