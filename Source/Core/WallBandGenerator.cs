using System;

namespace Weathering.Core
{
    internal static class WallBandGenerator
    {
        internal const int Version = 4;

        internal const int Cells = 16;
        internal const int PixelsPerCell = 128;
        internal const int Width = Cells * PixelsPerCell;
        internal const int Height = 1024;
        internal const int Variants = 3;
        internal const int Rows = 4 * Variants;
        internal const float Reach = 0.5f;
        internal const int Top = 16, Over = 6, Deep = PixelsPerCell / 2, Pitch = Over + Deep + Over;
        internal const int SootPixelsPerCell = 128, SootWidth = Cells * SootPixelsPerCell, SootHeight = 128, SootTop = 32, SootDeep = SootPixelsPerCell / 2;
        internal const float SootDepth = 0.40f;
        internal const float SootLayer = 0.72f, SootOver = 1.2f;

        internal static float SootV(float depth)
        {
            if (depth > Reach) depth = Reach;
            if (depth < 0f) depth = 0f;
            return (SootTop + depth * SootPixelsPerCell) / SootHeight;
        }

        internal const float MossDepth = 0.20f, TongueDepth = 0.36f;
        internal const float FilmDepth = 0.07f, BlotchDepth = 0.17f, RunDepth = 0.38f;
        internal const float CrustDepth = 0.075f, SpeckDepth = 0.22f;

        internal static int Row(int side, int variant)
        {
            return (side & 3) * Variants + variant;
        }

        internal static float V(int row, float depth)
        {
            if (depth > Reach) depth = Reach;
            if (depth < 0f) depth = 0f;
            return (Top + row * Pitch + Over + depth * PixelsPerCell) / Height;
        }

        internal static float U(int cell, int shift, float within)
        {
            int k = ((cell + shift) % Cells + Cells) % Cells;
            return (k + within) / Cells;
        }

        internal static void Line(int side, int line, out int variant, out int shift)
        {
            uint h = Hash.Mix(line * 4 + (side & 3), 0x5BA9D);
            variant = (int)(h % Variants);
            shift = (int)((h >> 8) & (Cells - 1));
        }

        internal static MapImage Generate()
        {
            var map = new MapImage(Width, Height);
            byte[] rgba = map.Rgba;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                rgba[i] = OutlineMapGenerator.Never;
                rgba[i + 1] = OutlineMapGenerator.Never;
                rgba[i + 2] = OutlineMapGenerator.Neither;
                rgba[i + 3] = OutlineMapGenerator.SandNever;
            }
            for (int side = 0; side < 4; side++)
                for (int variant = 0; variant < Variants; variant++)
                    Band(map, side, variant);
            return map;
        }

        internal static MapImage SootImage()
        {
            const int w = SootWidth, over = 8, h = SootDeep + over;
            const float ppc = SootPixelsPerCell;
            var density = new float[w * h];
            var mask = new bool[w * h];
            for (int layer = 0; layer < 2; layer++)
            {
                Array.Clear(mask, 0, mask.Length);
                uint state = Hash.Mix(0x50077 + layer * 977, 61) | 1U;
                int slots = layer == 0 ? Cells * 5 / 2 : Cells * 2;
                for (int slot = 0; slot < slots; slot++)
                {
                    float centre = (slot + Next(ref state)) * w / slots;
                    float half = (0.18f + 0.16f * Next(ref state)) * ppc;
                    float depth = (0.14f + 0.18f * Next(ref state)) * ppc;
                    bool there = layer == 0 ? Next(ref state) < 0.92f : Patch(centre, 0f, 256f, w / 256, 0x50078) > 0.42f;
                    for (int i = 0; i < 70; i++)
                    {
                        float t = 2f * Next(ref state) - 1f;
                        float reach = depth * (1f - t * t) * (0.2f + 0.8f * Next(ref state));
                        float cx = centre + half * t, cy = reach * Next(ref state);
                        float radius = (0.020f + 0.025f * Next(ref state)) * ppc;
                        if (!there) continue;
                        if (cy + radius > SootDepth * ppc) cy = SootDepth * ppc - radius;
                        for (int y = Math.Max(-over, (int)Math.Floor(cy - radius)); y < SootDeep && y <= (int)(cy + radius); y++)
                        {
                            float dy = y + 0.5f - cy;
                            float span = radius * radius - dy * dy;
                            if (span <= 0f) continue;
                            span = (float)Math.Sqrt(span);
                            for (int x = (int)Math.Ceiling(cx - span - 0.5f); x + 0.5f <= cx + span; x++) mask[(y + over) * w + Wrap(x, w)] = true;
                        }
                    }
                }
                var flat = new float[w * h];
                for (int y = 0; y < h; y++)
                {
                    float into = Math.Max(0f, (y - over + 0.5f) / ppc);
                    float fade = 0.92f * (0.30f + 0.70f * Math.Max(0f, 1f - into / 0.38f));
                    for (int x = 0; x < w; x++) flat[y * w + x] = mask[Math.Max(y, over) * w + x] ? fade : 0f;
                }
                Blur(flat, w, h, 2.2f * ppc / 120f);
                for (int i = 0; i < flat.Length; i++) density[i] = 1f - (1f - density[i]) * (1f - SootLayer * flat[i]);
            }
            var map = new MapImage(SootWidth, SootHeight);
            for (int row = 0; row < SootHeight; row++)
            {
                int y = Math.Max(0, row - SootTop);
                for (int x = 0; x < w; x++)
                {
                    int o = map.Offset(x, row);
                    float value = y < SootDeep - 1 ? density[(y + over) * w + x] / (SootLayer * SootOver) : 0f;
                    map.Rgba[o] = 255;
                    map.Rgba[o + 1] = 255;
                    map.Rgba[o + 2] = 255;
                    map.Rgba[o + 3] = (byte)(value <= 0f ? 0 : value >= 1f ? 255 : (int)(value * 255f + 0.5f));
                }
            }
            return map;
        }

        private static float Next(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state >> 8) / 16777216f;
        }

        private static void Blur(float[] values, int w, int h, float sigma)
        {
            int reach = (int)Math.Ceiling(3f * sigma);
            var weights = new float[2 * reach + 1];
            float sum = 0f;
            for (int k = -reach; k <= reach; k++) sum += weights[k + reach] = (float)Math.Exp(-k * k / (2f * sigma * sigma));
            for (int k = 0; k < weights.Length; k++) weights[k] /= sum;
            var pass = new float[values.Length];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float total = 0f;
                    for (int k = -reach; k <= reach; k++) total += weights[k + reach] * values[y * w + Wrap(x + k, w)];
                    pass[y * w + x] = total;
                }
            }
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float total = 0f;
                    for (int k = -reach; k <= reach; k++) total += weights[k + reach] * pass[Math.Min(h - 1, Math.Max(0, y + k)) * w + x];
                    values[y * w + x] = total;
                }
            }
        }

        private static void Band(MapImage map, int side, int variant)
        {
            const int w = Width, h = Deep;
            const float ppc = PixelsPerCell;
            var moss = new float[w * h];
            var stain = new float[w * h];
            var rust = new float[w * h];
            var tone = new byte[w * h];
            for (int i = 0; i < moss.Length; i++)
            {
                moss[i] = 2f;
                stain[i] = 2f;
                rust[i] = 2f;
                tone[i] = OutlineMapGenerator.ToneBase;
            }
            int salt = (int)(Hash.Mix(side * 31 + variant, 0x77A1) & 0x3FFFFF);

            const int mossColumns = 320;
            float step = w / (float)mossColumns;
            float rim = 0.04f * ppc, deep = MossDepth * ppc;
            for (int gy = 0; gy * step < TongueDepth * ppc + step; gy++)
            {
                for (int gx = 0; gx < mossColumns; gx++)
                {
                    uint hash = Hash.Mix(gx * 7919 + salt, gy * 104729 + 11);
                    float px = (gx + Unit(hash, 0)) * step, py = (gy + Unit(hash, 8)) * step;
                    float here = deep * (0.38f + 0.62f * Patch(px, 0f, 128f, w / 128, salt + 7));
                    float favour = Favour(px, py, salt + 1);
                    float jitter = 0.08f * (Unit(hash, 16) - 0.5f);
                    if (py > here)
                    {
                        float pick = (Patch(px, 0f, 256f, w / 256, salt + 17) - 0.48f) / 0.34f;
                        if (pick <= 0f) continue;
                        float tongue = here + (TongueDepth * ppc - here) * Math.Min(1f, pick);
                        if (py > tongue) continue;
                        float into = (py - here) / (TongueDepth * ppc - here);
                        float late = 0.60f + 0.36f * into + 0.30f * (1f - Patch(px, py, 64f, w / 64, salt + 19)) + jitter;
                        float rimWhen = 0.14f + 1.05f * (1f - Favour(px, 0.5f * here, salt + 1)) + 0.30f * into;
                        if (rimWhen > late) late = rimWhen;
                        if (late > 0.97f) continue;
                        Disc(w, h, moss, tone, px, py, (0.040f + 0.035f * Unit(hash, 24)) * ppc, late, side);
                        continue;
                    }
                    float inward = py <= rim ? 0f : (py - rim) / (here - rim);
                    float t = 0.03f + 0.55f * inward + 1.05f * (1f - favour) * (1f - 0.35f * inward) + jitter;
                    if (t > 0.97f) continue;
                    if (t < 0.02f) t = 0.02f;
                    float radius = (0.028f + 0.040f * Unit(hash, 24)) * ppc * (1f + 0.25f * inward);
                    Disc(w, h, moss, tone, px, py, radius, t, side);
                }
            }
            for (int gy = 0; gy * step < deep + step; gy++)
            {
                for (int gx = 0; gx < mossColumns; gx++)
                {
                    uint hash = Hash.Mix(gx * 7919 + salt + 5, gy * 104729 + 17);
                    if (Unit(hash, 0) > 0.10f) continue;
                    float px = (gx + Unit(hash, 8)) * step, py = (gy + Unit(hash, 16)) * step;
                    const float radius = 1.5f;
                    for (int y = (int)(py - radius); y <= (int)(py + radius) + 1; y++)
                    {
                        if (y < 0 || y >= h) continue;
                        for (int x = (int)(px - radius); x <= (int)(px + radius) + 1; x++)
                        {
                            int i = y * w + Wrap(x, w);
                            if (moss[i] > 1f || tone[i] != OutlineMapGenerator.ToneBase) continue;
                            float dx = x + 0.5f - px, dy = y + 0.5f - py;
                            if (dx * dx + dy * dy <= radius * radius) tone[i] = OutlineMapGenerator.ToneSpeck;
                        }
                    }
                }
            }

            for (int x = 0; x < w; x++)
            {
                float film = (0.012f + (FilmDepth - 0.012f) * (0.65f * Patch(x, 0f, 128f, w / 128, salt + 10) + 0.35f * Patch(x, 0f, 16f, w / 16, salt + 14))) * ppc;
                float from = FilmWhen(x, salt);
                for (int y = 0; y < h && y + 0.5f < film; y++)
                {
                    float t = from + 0.10f * ((y + 0.5f) / film);
                    if (t < stain[y * w + x]) stain[y * w + x] = t;
                }
            }
            const int runSlots = 128;
            float runStep = w / (float)runSlots;
            for (int slot = 0; slot < runSlots; slot++)
            {
                uint hash = Hash.Mix(slot * 7919 + salt + 31, 37);
                if (Unit(hash, 0) > 0.42f) continue;
                float cx = (slot + Unit(hash, 8)) * runStep;
                float half = (0.014f + 0.016f * Unit(hash, 16)) * ppc;
                float pick = Unit(hash, 24);
                float length = (0.07f + (RunDepth - 0.07f) * pick * pick) * ppc;
                float from = FilmWhen(cx, salt) + 0.05f;
                for (int y = 0; y < h && y < length + 1f; y++)
                {
                    float d = y + 0.5f;
                    float t = from + 0.34f * Math.Min(1f, d / length);
                    if (t > 0.97f) break;
                    float left = length - d;
                    float thin = half * (1f - 0.40f * d / length);
                    float wide = left >= thin ? thin : left <= 0f ? 0f : (float)Math.Sqrt(thin * thin - (thin - left) * (thin - left));
                    for (int x = (int)(cx - half) - 1; x <= (int)(cx + half) + 1; x++)
                    {
                        if (Math.Abs(x + 0.5f - cx) > wide) continue;
                        int i = y * w + Wrap(x, w);
                        if (t < stain[i]) stain[i] = t;
                    }
                }
            }
            const int blotchColumns = 188;
            float blotchStep = w / (float)blotchColumns;
            float blotchDeep = BlotchDepth * ppc;
            for (int gy = 0; gy * blotchStep < blotchDeep; gy++)
            {
                for (int gx = 0; gx < blotchColumns; gx++)
                {
                    uint hash = Hash.Mix(gx * 7919 + salt + 21, gy * 104729 + 23);
                    float px = (gx + Unit(hash, 0)) * blotchStep, py = (gy + Unit(hash, 8)) * blotchStep;
                    float gather = Patch(px, 0f, 256f, w / 256, salt + 12);
                    if (gather < 0.70f) continue;
                    float here = blotchDeep * (gather - 0.70f) / 0.30f;
                    if (py > here) continue;
                    float t = 0.14f + 0.45f * (1f - Patch(px, py, 64f, w / 64, salt + 2)) + 1.3f * (1f - gather) + 0.20f * (py / blotchDeep) + 0.08f * (Unit(hash, 16) - 0.5f);
                    if (t > 0.97f) continue;
                    if (t < 0.02f) t = 0.02f;
                    Disc(w, h, stain, null, px, py, (0.050f + 0.050f * Unit(hash, 24)) * ppc, t, side);
                }
            }

            const int rustColumns = 576;
            float rustStep = w / (float)rustColumns;
            float crust = CrustDepth * ppc, speck = SpeckDepth * ppc;
            for (int gy = 0; gy * rustStep < speck; gy++)
            {
                for (int gx = 0; gx < rustColumns; gx++)
                {
                    uint hash = Hash.Mix(gx * 7919 + salt + 41, gy * 104729 + 43);
                    float px = (gx + Unit(hash, 0)) * rustStep, py = (gy + Unit(hash, 8)) * rustStep;
                    if (py > speck) continue;
                    float favour = 0.55f * Patch(px, py, 64f, w / 64, salt + 3) + 0.45f * Patch(px, 0f, 256f, w / 256, salt + 13);
                    float jitter = 0.08f * (Unit(hash, 16) - 0.5f);
                    float here = crust * (0.30f + 0.70f * Patch(px, 0f, 64f, w / 64, salt + 15));
                    if (py <= here)
                    {
                        float t = 0.08f + 1.40f * (1f - favour) + 0.10f * (py / here) + jitter;
                        if (t > 0.97f) continue;
                        if (t < 0.02f) t = 0.02f;
                        Disc(w, h, rust, null, px, py, (0.012f + 0.026f * Unit(hash, 24)) * ppc, t, side);
                    }
                    else if (py > crust)
                    {
                        float far = (py - crust) / (speck - crust);
                        if (Unit(hash, 24) > 0.045f * (1f - 0.7f * far)) continue;
                        float t = 0.30f + 0.80f * (1f - favour) + 0.25f * far + jitter;
                        if (t > 0.97f) continue;
                        Disc(w, h, rust, null, px, py, (0.007f + 0.009f * Unit(hash, 0)) * ppc, t, side);
                    }
                }
            }

            int y0 = Top + Row(side, variant) * Pitch;
            float reach = h - 1f;
            for (int row = 0; row < Pitch; row++)
            {
                int y = row - Over;
                if (y < 0) y = 0;
                if (y >= h) y = h - 1;
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    int o = map.Offset(x, y0 + row);
                    map.Rgba[o] = ToByte(moss[i]);
                    map.Rgba[o + 1] = ToByte(stain[i]);
                    map.Rgba[o + 2] = rust[i] <= 1f ? OutlineMapGenerator.RustByte(rust[i]) : OutlineMapGenerator.Neither;
                    if (moss[i] <= 1f)
                    {
                        map.Rgba[o + 3] = tone[i];
                        continue;
                    }
                    float d = y + 0.5f;
                    float far = d <= deep ? 0f : Math.Min(1f, (d - deep) / (reach - deep));
                    float lies = d <= deep
                        ? OutlineMapGenerator.SandEdge - (OutlineMapGenerator.SandEdge - OutlineMapGenerator.SandRim) * (d / deep)
                        : OutlineMapGenerator.SandRim - (OutlineMapGenerator.SandRim - OutlineMapGenerator.SandCore) * far;
                    float when = lies + (1f - far) * (
                        OutlineMapGenerator.SandDrift * (1f - Patch(x, y, 32f, w / 32, salt + 4))
                        + OutlineMapGenerator.SandGrain * (Patch(x, y, 16f, w / 16, salt + 6) - 0.5f));
                    map.Rgba[o + 3] = OutlineMapGenerator.SandByte(when);
                }
            }
        }

        private static float Favour(float x, float y, int salt)
        {
            return 0.50f * Patch(x, y, 64f, Width / 64, salt) + 0.50f * Patch(x, 0f, 256f, Width / 256, salt + 101);
        }

        private static float FilmWhen(float x, int salt)
        {
            return 0.06f + 0.78f * (1f - Patch(x, 0f, 256f, Width / 256, salt + 11));
        }

        private static void Disc(int w, int h, float[] when, byte[] tone, float cx, float cy, float radius, float t, int side)
        {
            if (radius < 0.8f) radius = 0.8f;
            int left = (int)Math.Floor(cx - radius), right = (int)Math.Floor(cx + radius) + 1;
            int bottom = Math.Max(0, (int)(cy - radius)), top = Math.Min(h - 1, (int)(cy + radius) + 1);
            float r2 = radius * radius;
            for (int y = bottom; y <= top; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float q2 = dx * dx + dy * dy;
                    if (q2 > r2) continue;
                    int i = y * w + Wrap(x, w);
                    if (t >= when[i]) continue;
                    when[i] = t;
                    if (tone == null) continue;
                    float east, north;
                    switch (side & 3)
                    {
                        case 0: east = dx; north = -dy; break;
                        case 1: east = -dy; north = dx; break;
                        case 2: east = dx; north = dy; break;
                        default: east = dy; north = dx; break;
                    }
                    bool crescent = q2 > 0.40f * r2 && (east - north) > 0.62f * radius;
                    tone[i] = crescent ? OutlineMapGenerator.ToneShade : OutlineMapGenerator.ToneBase;
                }
            }
        }

        private static float Patch(float x, float y, float period, int around, int salt)
        {
            float fx = x / period, fy = y / period;
            int ix = (int)Math.Floor(fx), iy = (int)Math.Floor(fy);
            float tx = fx - ix, ty = fy - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            int x0 = Wrap(ix, around), x1 = Wrap(ix + 1, around);
            float a = Hash.Unit(Hash.Mix(x0 * 7919 + salt, iy));
            float b = Hash.Unit(Hash.Mix(x1 * 7919 + salt, iy));
            float c = Hash.Unit(Hash.Mix(x0 * 7919 + salt, iy + 1));
            float d = Hash.Unit(Hash.Mix(x1 * 7919 + salt, iy + 1));
            float value = (a + (b - a) * tx) * (1f - ty) + (c + (d - c) * tx) * ty;
            value = (value - 0.2f) / 0.6f;
            return value < 0f ? 0f : value > 1f ? 1f : value;
        }

        private static int Wrap(int value, int size)
        {
            value %= size;
            return value < 0 ? value + size : value;
        }

        private static float Unit(uint hash, int shift)
        {
            return ((hash >> shift) & 0xFFU) / 256f;
        }

        private static byte ToByte(float t)
        {
            if (t > 1f) return OutlineMapGenerator.Never;
            int value = (int)(t * 255f + 0.5f);
            return (byte)(value < 0 ? 0 : value > 254 ? 254 : value);
        }
    }
}
