using System;

namespace Weathering.Core
{
    internal static class OutlineMapGenerator
    {
        internal const int Version = 7;

        internal const byte Never = 255;
        internal const byte ToneBase = 204;
        internal const byte ToneShade = 143;
        internal const byte ToneSpeck = 250;

        internal const float MossDepth = 0.17f;
        internal const float StainDepth = 0.14f;

        internal static MapImage Generate(MapImage source, AtlasLayout layout, float pixelsPerCell, bool mirrored = false)
        {
            int width = source.Width, height = source.Height;
            var map = new MapImage(width, height);
            byte[] rgba = map.Rgba;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                rgba[i] = Never;
                rgba[i + 1] = Never;
                rgba[i + 2] = Never;
                rgba[i + 3] = ToneBase;
            }
            if (!(pixelsPerCell >= 8f)) return map;

            for (int tile = 0; tile < layout.cols * layout.rows; tile++)
            {
                int x0, y0, w, h;
                TileRect(layout, tile, width, height, out x0, out y0, out w, out h);
                if (w >= 4 && h >= 4) Tile(source, map, x0, y0, w, h, pixelsPerCell, tile, mirrored, !layout.IsAtlas);
            }
            return map;
        }

        private static void TileRect(AtlasLayout layout, int tile, int width, int height, out int x0, out int y0, out int w, out int h)
        {
            if (!layout.IsAtlas)
            {
                x0 = 0;
                y0 = 0;
                w = width;
                h = height;
                return;
            }
            int column = tile % layout.cols, row = tile / layout.cols;
            x0 = (int)Math.Round((column * layout.cell + layout.padding) * width);
            y0 = (int)Math.Round((row * layout.cell + layout.padding) * height);
            w = (int)Math.Round(layout.content * width);
            h = (int)Math.Round(layout.content * height);
            if (x0 + w > width) w = width - x0;
            if (y0 + h > height) h = height - y0;
        }

        private static void Tile(MapImage source, MapImage map, int x0, int y0, int w, int h, float ppc, int tile, bool mirrored, bool borderIsOutline)
        {
            var outside = new bool[w * h];
            bool[] own = mirrored ? new bool[w * h] : null;
            bool any = false;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool empty = source.Rgba[source.Offset(x0 + x, y0 + y) + 3] < 128;
                    if (mirrored)
                    {
                        own[y * w + x] = !empty;
                        if (empty) empty = source.Rgba[source.Offset(x0 + w - 1 - x, y0 + y) + 3] < 128;
                    }
                    outside[y * w + x] = empty;
                    if (!empty) any = true;
                }
            }
            if (!any) return;
            float[] depth = borderIsOutline ? DepthFromBorderToo(outside, w, h, !mirrored) : DistanceField.Compute(outside, w, h);

            float thickest = 0f;
            for (int i = 0; i < depth.Length; i++)
                if (!outside[i] && depth[i] < DistanceField.Far && depth[i] > thickest) thickest = depth[i];
            float slight = Math.Min(1f, 0.55f * thickest / (MossDepth * ppc));
            if (slight < 0.1f) slight = 0.1f;
            float lump = slight < 0.35f ? 0.35f : slight;

            var moss = new float[w * h];
            var stain = new float[w * h];
            var rust = new float[w * h];
            var tone = new byte[w * h];
            for (int i = 0; i < moss.Length; i++)
            {
                moss[i] = 2f;
                stain[i] = 2f;
                rust[i] = 2f;
                tone[i] = ToneBase;
            }
            uint shape = 2166136261U;
            for (int i = 0; i < outside.Length; i++) shape = (shape ^ (outside[i] ? 1U : 0U)) * 16777619U;
            int salt = (int)(Hash.Mix((int)shape, tile * 7919 + w * 31 + h) & 0x3FFFFF);

            float step = Math.Max(2f, 0.040f * ppc);
            float rim = 0.04f * ppc * slight, deep = MossDepth * ppc * slight;
            float patch = 0.42f * ppc;
            for (int gy = 0; gy * step < h; gy++)
            {
                for (int gx = 0; gx * step < w; gx++)
                {
                    uint hash = Hash.Mix(gx * 7919 + salt, gy * 104729 + 11);
                    float px = (gx + Unit(hash, 0)) * step, py = (gy + Unit(hash, 8)) * step;
                    int ix = (int)px, iy = (int)py;
                    if (ix >= w || iy >= h || outside[iy * w + ix]) continue;
                    float d = depth[iy * w + ix];
                    if (d > deep) continue;
                    float inward = d <= rim ? 0f : (d - rim) / (deep - rim);
                    float favour = Patch(px, py, patch, salt + 1);
                    float t = 0.04f + 0.62f * inward + 0.95f * (1f - favour) * (1f - 0.35f * inward) + 0.08f * (Unit(hash, 16) - 0.5f);
                    if (t > 0.97f) continue;
                    if (t < 0.02f) t = 0.02f;
                    float radius = (0.022f + 0.030f * Unit(hash, 24)) * ppc * (1f + 0.3f * inward) * lump;
                    Disc(w, h, outside, moss, tone, px, py, radius, t, true);
                }
            }
            for (int gy = 0; gy * step < h; gy++)
            {
                for (int gx = 0; gx * step < w; gx++)
                {
                    uint hash = Hash.Mix(gx * 7919 + salt + 5, gy * 104729 + 17);
                    if (Unit(hash, 0) > 0.10f) continue;
                    float px = (gx + Unit(hash, 8)) * step, py = (gy + Unit(hash, 16)) * step;
                    float radius = Math.Max(0.8f, 0.011f * ppc);
                    for (int y = (int)(py - radius); y <= (int)(py + radius); y++)
                    {
                        for (int x = (int)(px - radius); x <= (int)(px + radius); x++)
                        {
                            if (x < 0 || y < 0 || x >= w || y >= h) continue;
                            int i = y * w + x;
                            if (moss[i] > 1f || tone[i] != ToneBase) continue;
                            if ((x - px) * (x - px) + (y - py) * (y - py) <= radius * radius) tone[i] = ToneSpeck;
                        }
                    }
                }
            }

            float stainStep = Math.Max(3f, 0.085f * ppc);
            for (int gy = 0; gy * stainStep < h; gy++)
            {
                for (int gx = 0; gx * stainStep < w; gx++)
                {
                    uint hash = Hash.Mix(gx * 7919 + salt + 21, gy * 104729 + 23);
                    float px = (gx + Unit(hash, 0)) * stainStep, py = (gy + Unit(hash, 8)) * stainStep;
                    int ix = (int)px, iy = (int)py;
                    if (ix >= w || iy >= h || outside[iy * w + ix]) continue;
                    float stainAt = depth[iy * w + ix];
                    float stainDeep = StainDepth * ppc * slight;
                    if (stainAt > stainDeep) continue;
                    float t = 0.08f + 0.72f * (1f - Patch(px, py, patch * 0.55f, salt + 2)) + 0.12f * (stainAt / stainDeep) + 0.08f * (Unit(hash, 16) - 0.5f);
                    if (t > 0.97f) continue;
                    if (t < 0.02f) t = 0.02f;
                    Disc(w, h, outside, stain, null, px, py, (0.045f + 0.045f * Unit(hash, 24)) * ppc * lump, t, false);
                }
            }

            float rustStep = Math.Max(2f, 0.028f * ppc);
            for (int gy = 0; gy * rustStep < h; gy++)
            {
                for (int gx = 0; gx * rustStep < w; gx++)
                {
                    uint hash = Hash.Mix(gx * 7919 + salt + 41, gy * 104729 + 43);
                    float px = (gx + Unit(hash, 0)) * rustStep, py = (gy + Unit(hash, 8)) * rustStep;
                    int ix = (int)px, iy = (int)py;
                    if (ix >= w || iy >= h || outside[iy * w + ix]) continue;
                    if (depth[iy * w + ix] > 0.055f * ppc * slight) continue;
                    float t = 0.08f + 0.95f * (1f - Patch(px, py, patch * 0.6f, salt + 3)) + 0.08f * (Unit(hash, 16) - 0.5f);
                    if (t > 0.97f) continue;
                    if (t < 0.02f) t = 0.02f;
                    Disc(w, h, outside, rust, null, px, py, (0.010f + 0.016f * Unit(hash, 24)) * ppc, t, false);
                }
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (own != null && !own[i]) continue;
                    int o = map.Offset(x0 + x, y0 + y);
                    map.Rgba[o] = ToByte(moss[i]);
                    map.Rgba[o + 1] = ToByte(stain[i]);
                    map.Rgba[o + 2] = ToByte(rust[i]);
                    map.Rgba[o + 3] = tone[i];
                }
            }
        }

        private static float[] DepthFromBorderToo(bool[] outside, int w, int h, bool right)
        {
            int pw = w + 2, ph = h + 2;
            var padded = new bool[pw * ph];
            for (int y = 0; y < ph; y++)
                for (int x = 0; x < pw; x++)
                {
                    if (x == 0 || y == 0 || y == ph - 1) padded[y * pw + x] = true;
                    else if (x == pw - 1) padded[y * pw + x] = right;
                    else padded[y * pw + x] = outside[(y - 1) * w + (x - 1)];
                }
            float[] wide = DistanceField.Compute(padded, pw, ph);
            var depth = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    depth[y * w + x] = wide[(y + 1) * pw + (x + 1)];
            return depth;
        }

        private static void Disc(int w, int h, bool[] outside, float[] when, byte[] tone, float cx, float cy, float radius, float t, bool shaded)
        {
            if (radius < 0.8f) radius = 0.8f;
            int left = Math.Max(0, (int)(cx - radius)), right = Math.Min(w - 1, (int)(cx + radius) + 1);
            int bottom = Math.Max(0, (int)(cy - radius)), top = Math.Min(h - 1, (int)(cy + radius) + 1);
            float r2 = radius * radius;
            for (int y = bottom; y <= top; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float q2 = dx * dx + dy * dy;
                    if (q2 > r2) continue;
                    int i = y * w + x;
                    if (outside[i] || t >= when[i]) continue;
                    when[i] = t;
                    if (!shaded) continue;
                    bool crescent = q2 > 0.30f * r2 && (dx - dy) > 0.50f * radius;
                    tone[i] = crescent ? ToneShade : ToneBase;
                }
            }
        }

        private static float Patch(float x, float y, float period, int salt)
        {
            float fx = x / period, fy = y / period;
            int ix = (int)Math.Floor(fx), iy = (int)Math.Floor(fy);
            float tx = fx - ix, ty = fy - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Hash.Unit(Hash.Mix(ix * 7919 + salt, iy));
            float b = Hash.Unit(Hash.Mix((ix + 1) * 7919 + salt, iy));
            float c = Hash.Unit(Hash.Mix(ix * 7919 + salt, iy + 1));
            float d = Hash.Unit(Hash.Mix((ix + 1) * 7919 + salt, iy + 1));
            float value = (a + (b - a) * tx) * (1f - ty) + (c + (d - c) * tx) * ty;
            value = (value - 0.2f) / 0.6f;
            return value < 0f ? 0f : value > 1f ? 1f : value;
        }

        private static float Unit(uint hash, int shift)
        {
            return ((hash >> shift) & 0xFFU) / 256f;
        }

        private static byte ToByte(float t)
        {
            if (t > 1f) return Never;
            int value = (int)(t * 255f + 0.5f);
            return (byte)(value < 0 ? 0 : value > 254 ? 254 : value);
        }
    }
}
