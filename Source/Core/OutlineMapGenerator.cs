using System;

namespace Weathering.Core
{
    internal static class OutlineMapGenerator
    {
        internal const int Version = 10;
        internal const int MarksVersion = 1;

        internal const byte Never = 255;
        internal const byte ToneBase = 204;
        internal const byte ToneShade = 143;
        internal const byte ToneSpeck = 250;
        internal const byte SandFirst = 143, SandLast = 249, SandNever = 250;
        internal const byte RustLast = 127, Neither = 128, SurfaceLast = 129, SurfaceFirst = 255;

        internal const float MossDepth = 0.17f;
        internal const float StainDepth = 0.14f;

        internal static MapImage Generate(MapImage source, AtlasLayout layout, float pixelsPerCell, bool mirrored = false, float most = 1f, int marks = 0,
            bool mossOnly = false)
        {
            int width = source.Width, height = source.Height;
            var map = new MapImage(width, height, Scratch.Bytes(width * height * 4));
            byte[] rgba = map.Rgba;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                rgba[i] = Never;
                rgba[i + 1] = Never;
                rgba[i + 2] = Neither;
                rgba[i + 3] = SandNever;
            }
            if (!(pixelsPerCell >= 8f)) return map;

            for (int tile = 0; tile < layout.cols * layout.rows; tile++)
            {
                int x0, y0, w, h;
                TileRect(layout, tile, width, height, out x0, out y0, out w, out h);
                if (w < 4 || h < 4) continue;
                int mark = Scratch.Mark();
                Tile(source, map, x0, y0, w, h, pixelsPerCell, tile, mirrored, !layout.IsAtlas, most, marks, mossOnly);
                Scratch.Release(mark);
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

        private static void Tile(MapImage source, MapImage map, int x0, int y0, int w, int h, float ppc, int tile, bool mirrored, bool borderIsOutline, float most, int marks,
            bool mossOnly)
        {
            var outside = Scratch.Bools(w * h);
            bool[] own = mirrored ? Scratch.Bools(w * h) : null;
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
            float slight = Math.Min(most, 0.55f * thickest / (MossDepth * ppc));
            if (slight < 0.1f) slight = 0.1f;
            float lump = slight < 0.35f ? 0.35f : slight;

            var moss = Scratch.Floats(w * h);
            float[] stain = mossOnly ? null : Scratch.Floats(w * h);
            float[] rust = mossOnly ? null : Scratch.Floats(w * h);
            var tone = Scratch.Bytes(w * h);
            for (int i = 0; i < moss.Length; i++)
            {
                moss[i] = 2f;
                tone[i] = ToneBase;
            }
            for (int i = 0; !mossOnly && i < stain.Length; i++)
            {
                stain[i] = 2f;
                rust[i] = 2f;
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

            bool[] blank = outside;
            if (own != null && !mossOnly)
            {
                blank = Scratch.Bools(w * h);
                for (int i = 0; i < blank.Length; i++) blank[i] = !own[i];
            }
            var shade = new Shade();
            float[] surface = mossOnly ? null : Surfaces(source, x0, y0, w, h, blank, depth, ppc, salt, shade);

            if (marks != 0 && !mossOnly) PictureMarks(source, x0, y0, w, h, outside, blank, depth, ppc, salt, slight, lump, shade, surface, borderIsOutline, stain, rust);

            float stainStep = Math.Max(3f, 0.085f * ppc);
            for (int gy = 0; marks == 0 && !mossOnly && gy * stainStep < h; gy++)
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
            for (int gy = 0; marks == 0 && !mossOnly && gy * rustStep < h; gy++)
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

            float sandReach = Math.Max(deep * 1.05f + 1f, Math.Min(thickest, 0.45f * ppc));
            float drift = 0.26f * ppc, grain = Math.Max(3f, 0.11f * ppc);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (own != null && !own[i]) continue;
                    int o = map.Offset(x0 + x, y0 + y);
                    map.Rgba[o] = ToByte(moss[i]);
                    if (mossOnly)
                    {
                        map.Rgba[o + 1] = Never;
                        map.Rgba[o + 2] = Neither;
                    }
                    else
                    {
                        map.Rgba[o + 1] = ToByte(stain[i]);
                        map.Rgba[o + 2] = rust[i] <= 1f ? RustByte(rust[i]) : outside[i] ? Neither : SurfaceByte(surface[i]);
                    }
                    if (outside[i])
                    {
                        map.Rgba[o + 3] = SandNever;
                        continue;
                    }
                    if (moss[i] <= 1f)
                    {
                        map.Rgba[o + 3] = tone[i];
                        continue;
                    }
                    float d = depth[i] < DistanceField.Far ? depth[i] : sandReach;
                    float lies = d <= deep
                        ? SandEdge - (SandEdge - SandRim) * (deep > 0f ? d / deep : 1f)
                        : SandRim - (SandRim - SandCore) * Math.Min(1f, (d - deep) / (sandReach - deep));
                    float when = lies
                        + SandDrift * (1f - Patch(x, y, drift, salt + 4))
                        + SandGrain * (Patch(x, y, grain, salt + 6) - 0.5f);
                    map.Rgba[o + 3] = SandByte(when);
                }
            }
        }

        internal const float SandEdge = 0.92f, SandRim = 0.56f, SandCore = 0.04f, SandDrift = 0.34f, SandGrain = 0.10f;

        internal static byte SandByte(float when)
        {
            if (when < 0.02f) when = 0.02f;
            if (when > 0.97f) when = 0.97f;
            return (byte)(SandFirst + (int)(when * (SandLast - SandFirst) + 0.5f));
        }

        internal static float SandWhen(byte a)
        {
            return (a - SandFirst) / (float)(SandLast - SandFirst);
        }

        internal static byte RustByte(float t)
        {
            int value = (int)(t * RustLast + 0.5f);
            return (byte)(value < 0 ? 0 : value > RustLast ? RustLast : value);
        }

        internal static float RustWhen(byte b)
        {
            return b <= RustLast ? b / (float)RustLast : 2f;
        }

        internal static byte SurfaceByte(float when)
        {
            if (when > 1f) return Neither;
            if (when < 0f) when = 0f;
            return (byte)(SurfaceFirst - (int)(when * (SurfaceFirst - SurfaceLast) + 0.5f));
        }

        internal static float SurfaceWhen(byte b)
        {
            return b >= SurfaceLast ? (SurfaceFirst - b) / (float)(SurfaceFirst - SurfaceLast) : 2f;
        }

        internal const float SurfaceSpread = 0.10f;

        private static float[] Surfaces(MapImage source, int x0, int y0, int w, int h, bool[] outside, float[] depth, float ppc, int salt, Shade shade)
        {
            var when = Scratch.Floats(w * h);
            var light = Scratch.Floats(w * h);
            shade.light = light;
            var mass = Scratch.Floats(w * h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    when[i] = 2f;
                    if (outside[i]) continue;
                    int o = source.Offset(x0 + x, y0 + y);
                    light[i] = (0.299f * source.Rgba[o] + 0.587f * source.Rgba[o + 1] + 0.114f * source.Rgba[o + 2]) / 255f;
                    mass[i] = 1f;
                }
            }
            int radius = Math.Max(1, (int)(0.018f * ppc * 0.9f + 0.5f));
            var spare = Scratch.Floats(w * h);
            for (int pass = 0; pass < 3; pass++)
            {
                Box(light, spare, w, h, radius);
                Box(mass, spare, w, h, radius);
            }
            for (int i = 0; i < light.Length; i++) light[i] = !outside[i] && mass[i] > 0.05f ? light[i] / mass[i] : 0f;

            var counts = new int[256];
            int counted = 0;
            float skin = 0.012f * ppc;
            for (int pass = 0; pass < 2 && counted < 16; pass++)
            {
                Array.Clear(counts, 0, counts.Length);
                counted = 0;
                for (int i = 0; i < light.Length; i++)
                {
                    if (outside[i] || (pass == 0 && depth[i] <= skin)) continue;
                    counts[(int)(light[i] * 255f + 0.5f) & 255]++;
                    counted++;
                }
            }
            if (counted == 0) return when;
            float low = Level(counts, counted, 0.15f), high = Level(counts, counted, 0.88f);
            float spread = high - low;
            float drift = 0.26f * ppc, grain = Math.Max(3f, 0.11f * ppc);
            shade.spread = spread;
            shade.told = spread >= SurfaceSpread;

            if (spread < SurfaceSpread)
            {
                for (int x = 0; x < w; x++)
                {
                    int y = h - 1;
                    while (y >= 0)
                    {
                        if (outside[y * w + x])
                        {
                            y--;
                            continue;
                        }
                        int top = y;
                        while (y >= 0 && !outside[y * w + x]) y--;
                        int run = top - y;
                        float shelf = Math.Min(0.32f * ppc, 0.42f * run);
                        for (int at = top; at > y && top - at < shelf; at--)
                            when[at * w + x] = 0.30f + 0.42f * (top - at) / Math.Max(shelf, 1f) + 0.30f * (1f - Patch(x, at, drift, salt + 4));
                    }
                }
                return when;
            }

            float middle = low + 0.55f * spread, half = 0.18f * Math.Max(spread, 0.05f);
            int apart = Math.Max(2, (int)(0.028f * ppc + 0.5f)), reach = Math.Max(3, (int)(0.075f * ppc + 0.5f));
            float scale = Math.Max(spread, 0.15f);
            var foot = Scratch.Floats(w * h);
            for (int x = 0; x < w; x++)
            {
                float carried = 0f;
                for (int y = h - 1; y >= 0; y--)
                {
                    int i = y * w + x;
                    float here = 0f;
                    if (!outside[i] && y - apart >= 0 && y + apart < h && !outside[(y - apart) * w + x] && !outside[(y + apart) * w + x])
                        here = Smooth(0.10f, 0.28f, (light[(y - apart) * w + x] - light[(y + apart) * w + x]) / scale);
                    carried = Math.Max(here, carried - 1f / reach);
                    foot[i] = carried;
                }
            }
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (outside[i]) continue;
                    float faces = Smooth(middle - half, middle + half, light[i]);
                    float drifts = 1f - Patch(x, y, drift, salt + 4);
                    float moment = 2f;
                    if (faces > 0.35f)
                        moment = 0.40f + 0.34f * drifts + 0.10f * (Patch(x, y, grain, salt + 6) - 0.5f) + 0.55f * (1f - faces);
                    float pocket = foot[i] * faces;
                    if (pocket > 0.15f) moment = Math.Min(moment, 0.16f + 0.30f * (1f - pocket) + 0.10f * drifts);
                    when[i] = moment < 0.02f ? 0.02f : moment;
                }
            }
            return when;
        }

        private sealed class Shade
        {
            internal float[] light;
            internal float spread;
            internal bool told;
        }

        internal const float LineReach = 0.10f, PlateFree = 0.60f, PlateKept = 0.88f, SandLate = 0.62f;

        private static void PictureMarks(MapImage source, int x0, int y0, int w, int h, bool[] outside, bool[] blank, float[] depth, float ppc, int salt,
            float slight, float lump, Shade shade, float[] surface, bool borderIsOutline, float[] stain, float[] rust)
        {
            int n = w * h;
            float scale = Math.Max(shade.spread, 0.15f);
            var sharp = Scratch.Floats(n);
            var wide = Scratch.Floats(n);
            var mass = Scratch.Floats(n);
            var spare = Scratch.Floats(n);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (blank[i]) continue;
                    int o = source.Offset(x0 + x, y0 + y);
                    sharp[i] = (0.299f * source.Rgba[o] + 0.587f * source.Rgba[o + 1] + 0.114f * source.Rgba[o + 2]) / 255f;
                    wide[i] = sharp[i];
                    mass[i] = 1f;
                }
            }
            int around = Math.Max(2, (int)(0.05f * ppc + 0.5f));
            for (int pass = 0; pass < 2; pass++)
            {
                Box(wide, spare, w, h, around);
                Box(mass, spare, w, h, around);
            }
            var crease = Scratch.Floats(n);
            var seam = Scratch.Floats(n);
            var line = Scratch.Bools(n);
            bool anyLine = false;
            int apart = Math.Max(2, (int)(0.028f * ppc + 0.5f));
            float[] light = shade.light;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (blank[i] || mass[i] <= 0.05f) continue;
                    float inner = Smooth(0.035f * ppc, 0.07f * ppc, depth[i]);
                    if (inner <= 0f) continue;
                    crease[i] = inner * Smooth(0.12f, 0.30f, (wide[i] / mass[i] - sharp[i]) / scale);
                    if (shade.told)
                    {
                        float across = 0f;
                        if (x - apart >= 0 && x + apart < w && !blank[i - apart] && !blank[i + apart])
                            across = Math.Abs(light[i + apart] - light[i - apart]);
                        if (y - apart >= 0 && y + apart < h && !blank[i - apart * w] && !blank[i + apart * w])
                            across = Math.Max(across, Math.Abs(light[i + apart * w] - light[i - apart * w]));
                        seam[i] = inner * Smooth(0.20f, 0.45f, across / scale);
                    }
                    line[i] = crease[i] > 0.5f || seam[i] > 0.6f;
                    anyLine |= line[i];
                }
            }
            float[] nearLine = anyLine ? DistanceField.Compute(line, w, h) : null;
            float patch = 0.42f * ppc;
            float reach = LineReach * ppc * lump;

            float fine = Math.Max(3f, 0.07f * ppc), mottle = Math.Max(3f, 0.055f * ppc);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (outside[i]) continue;
                    float gathers = 1f - Patch(x, y, patch * 0.55f, salt + 2);
                    if (crease[i] > 0.15f) Put(stain, i, 0.06f + 0.50f * (1f - crease[i]) + 0.30f * gathers);
                    float beside = nearLine != null && nearLine[i] < reach ? 1f - nearLine[i] / reach : 0f;
                    if (beside > 0f) Put(stain, i, 1.05f - 0.40f * beside + 0.35f * gathers);
                    Put(stain, i, 0.74f + 1.30f * (1f - Patch(x, y, 0.30f * ppc, salt + 7)) + 0.10f * (Patch(x, y, fine, salt + 8) - 0.5f));

                    float along = Math.Max(seam[i], 0.9f * crease[i]);
                    if (along > 0.5f) Put(rust, i, 0.15f + 0.30f * (1f - along) + 1.10f * (1f - Patch(x, y, patch * 0.6f, salt + 3)));
                    float plate = 0.65f * Patch(x, y, 0.17f * ppc, salt + 13) + 0.35f * Patch(x, y, mottle, salt + 14);
                    float moment;
                    if (surface[i] > SandLate)
                    {
                        if (plate <= PlateFree) continue;
                        moment = 0.30f + 0.67f * (1f - plate) / (1f - PlateFree);
                    }
                    else
                    {
                        if (plate <= PlateKept) continue;
                        moment = 0.60f + 0.37f * (1f - plate) / (1f - PlateKept);
                    }
                    Put(rust, i, moment - 0.12f * beside);
                }
            }

            Runs(w, h, outside, borderIsOutline, ppc, salt, slight, lump, stain);

            float stainStep = Math.Max(3f, 0.085f * ppc);
            float stainDeep = StainDepth * ppc * slight;
            int under = Math.Max(1, (int)(stainDeep + 1.5f));
            for (int gy = 0; gy * stainStep < h; gy++)
            {
                for (int gx = 0; gx * stainStep < w; gx++)
                {
                    uint hash = Hash.Mix(gx * 7919 + salt + 21, gy * 104729 + 23);
                    float px = (gx + Unit(hash, 0)) * stainStep, py = (gy + Unit(hash, 8)) * stainStep;
                    int ix = (int)px, iy = (int)py;
                    if (ix >= w || iy >= h || outside[iy * w + ix]) continue;
                    float stainAt = depth[iy * w + ix];
                    if (stainAt > stainDeep) continue;
                    bool grounded = iy - under < 0 ? borderIsOutline : outside[(iy - under) * w + ix];
                    float t = 0.28f + 1.30f * (1f - Patch(px, py, patch * 0.55f, salt + 2)) + 0.12f * (stainAt / stainDeep) + 0.08f * (Unit(hash, 16) - 0.5f)
                        - (grounded ? 0.22f : 0f);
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
                    if (Unit(hash, 4) > 0.45f) continue;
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
        }

        internal static void Runs(int w, int h, bool[] outside, bool borderIsOutline, float ppc, int salt, float slight, float lump, float[] stain)
        {
            float patch = 0.42f * ppc;
            float slot = Math.Max(4f, 0.075f * ppc);
            for (int s = 0; s * slot < w; s++)
            {
                uint hash = Hash.Mix(s * 7919 + salt + 61, 67);
                if (Unit(hash, 0) > 0.55f) continue;
                float cx = (s + Unit(hash, 8)) * slot;
                float half = Math.Max(1f, (0.012f + 0.020f * Unit(hash, 16)) * ppc * lump);
                float length = Math.Max(3f, (0.10f + 0.26f * Unit(hash, 24)) * ppc * Math.Max(slight, 0.35f));
                for (int x = Math.Max(0, (int)(cx - half)); x < w && x + 0.5f <= cx + half; x++)
                {
                    float off = Math.Abs(x + 0.5f - cx) / half;
                    bool above = borderIsOutline;
                    for (int y = h - 1; y >= 0; y--)
                    {
                        if (outside[y * w + x])
                        {
                            above = true;
                            continue;
                        }
                        if (!above) continue;
                        above = false;
                        float first = 0.10f + 0.60f * (1f - Patch(cx, y, patch, salt + 12));
                        for (int k = 0; k < length && y - k >= 0 && !outside[(y - k) * w + x]; k++)
                        {
                            float down = k / length;
                            if (off > 1f - 0.75f * down) break;
                            Put(stain, (y - k) * w + x, first + 0.55f * down);
                        }
                    }
                }
            }
        }

        private static void Put(float[] when, int i, float t)
        {
            if (t > 0.97f) return;
            if (t < 0.02f) t = 0.02f;
            if (t < when[i]) when[i] = t;
        }

        private static void Box(float[] values, float[] spare, int w, int h, int radius)
        {
            float each = 1f / (2 * radius + 1);
            for (int y = 0; y < h; y++)
            {
                float sum = 0f;
                int row = y * w;
                for (int x = 0; x <= radius && x < w; x++) sum += values[row + x];
                for (int x = 0; x < w; x++)
                {
                    spare[row + x] = sum * each;
                    if (x + radius + 1 < w) sum += values[row + x + radius + 1];
                    if (x - radius >= 0) sum -= values[row + x - radius];
                }
            }
            for (int x = 0; x < w; x++)
            {
                float sum = 0f;
                for (int y = 0; y <= radius && y < h; y++) sum += spare[y * w + x];
                for (int y = 0; y < h; y++)
                {
                    values[y * w + x] = sum * each;
                    if (y + radius + 1 < h) sum += spare[(y + radius + 1) * w + x];
                    if (y - radius >= 0) sum -= spare[(y - radius) * w + x];
                }
            }
        }

        private static float Level(int[] counts, int counted, float share)
        {
            int want = (int)(counted * share), seen = 0;
            for (int v = 0; v < 256; v++)
            {
                seen += counts[v];
                if (seen > want) return v / 255f;
            }
            return 1f;
        }

        private static float Smooth(float from, float to, float value)
        {
            float t = (value - from) / (to - from);
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * (3f - 2f * t);
        }

        private static float[] DepthFromBorderToo(bool[] outside, int w, int h, bool right)
        {
            int pw = w + 2, ph = h + 2;
            var padded = Scratch.Bools(pw * ph);
            for (int y = 0; y < ph; y++)
                for (int x = 0; x < pw; x++)
                {
                    if (x == 0 || y == 0 || y == ph - 1) padded[y * pw + x] = true;
                    else if (x == pw - 1) padded[y * pw + x] = right;
                    else padded[y * pw + x] = outside[(y - 1) * w + (x - 1)];
                }
            float[] wide = DistanceField.Compute(padded, pw, ph);
            var depth = Scratch.Floats(w * h);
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
