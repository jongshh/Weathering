using System;

namespace Weathering.Core
{
    internal static class FootProfile
    {
        internal const int Bands = 16, Sides = 4, Length = Bands * Sides;
        internal const byte None = 255;
        internal const int Bottom = 0, Right = 1, Top = 2, Left = 3;

        internal static bool IsPicture(MapImage map, int x, int y)
        {
            int o = map.Offset(x, y);
            return map.Rgba[o] != OutlineMapGenerator.Never || map.Rgba[o + 3] != OutlineMapGenerator.SandNever;
        }

        internal static byte[] Of(MapImage map)
        {
            int w = map.Width, h = map.Height;
            var profile = new byte[Length];
            for (int i = 0; i < Length; i++) profile[i] = None;
            for (int y = 0; y < h; y++)
            {
                int row = Math.Min(Bands - 1, y * Bands / h);
                int first = -1, last = -1;
                for (int x = 0; x < w; x++)
                {
                    if (!IsPicture(map, x, y)) continue;
                    if (first < 0) first = x;
                    last = x;
                    int column = Math.Min(Bands - 1, x * Bands / w);
                    Lower(profile, Bottom * Bands + column, y, h);
                    Lower(profile, Top * Bands + column, h - 1 - y, h);
                }
                if (first < 0) continue;
                Lower(profile, Left * Bands + row, first, w);
                Lower(profile, Right * Bands + row, w - 1 - last, w);
            }
            return profile;
        }

        private static void Lower(byte[] profile, int at, int distance, int size)
        {
            int value = distance * 254 / size;
            if (value < profile[at]) profile[at] = (byte)value;
        }

        internal static byte Nearest(byte[] profile, int side)
        {
            byte least = None;
            for (int k = 0; k < Bands; k++)
                if (profile[side * Bands + k] < least) least = profile[side * Bands + k];
            return least;
        }
    }

    internal struct Mound
    {
        public float along, across, halfAlong, halfAcross, alpha, shade;
        public int tile;
        public bool flip;
    }

    internal static class MoundPlan
    {
        internal const int Max = 8;
        internal const float From = 0.10f, Widest = 0.85f;
        internal const float StandCells = 0.12f, StandShare = 0.20f;

        internal static int Build(byte[] profile, int side, float alongCells, float acrossCells, float dust, int seed, Mound[] buffer)
        {
            if (profile == null || profile.Length != FootProfile.Length || !(alongCells > 0.05f) || !(acrossCells > 0.05f)) return 0;
            float grow = Smooth(From, 0.85f, dust);
            if (grow <= 0f) return 0;
            int from = side * FootProfile.Bands;
            byte least = FootProfile.Nearest(profile, side);
            if (least == FootProfile.None) return 0;
            byte beyond = FootProfile.Nearest(profile, (side + 2) % FootProfile.Sides);
            float height = Math.Max(0.05f, 1f - least / 254f - (beyond == FootProfile.None ? 0f : beyond / 254f)) * acrossCells;
            float stand = Math.Min(StandCells, StandShare * height);
            float band = alongCells / FootProfile.Bands;

            int room = Math.Min(Max, buffer.Length);
            int stretches = 0;
            for (int j = 0; j < FootProfile.Bands; j++)
                if (Stands(profile[from + j], least, acrossCells, stand) && (j == 0 || !Stands(profile[from + j - 1], least, acrossCells, stand))) stretches++;
            int count = 0, k = 0;
            while (k < FootProfile.Bands && count < room)
            {
                if (!Stands(profile[from + k], least, acrossCells, stand))
                {
                    k++;
                    continue;
                }
                int end = k;
                while (end + 1 < FootProfile.Bands && Stands(profile[from + end + 1], least, acrossCells, stand)) end++;
                float start = k * band, width = (end + 1 - k) * band;
                stretches--;
                int heaps = Math.Max(1, Math.Min((int)Math.Ceiling(width / Widest), room - count - stretches));
                for (int i = 0; i < heaps && count < room; i++)
                {
                    uint hash = Hash.Mix(seed, 9001 + count * 31 + side);
                    float a = start + width * i / heaps, b = start + width * (i + 1) / heaps;
                    int ka = Math.Min(end, (int)(a / band + 0.001f)), kb = Math.Min(end, Math.Max(ka, (int)(b / band - 0.001f)));
                    byte lowest = FootProfile.None;
                    for (int j = ka; j <= kb; j++)
                        if (profile[from + j] < lowest) lowest = profile[from + j];
                    float foot = lowest / 254f * acrossCells;
                    float halfAcross = (0.12f + 0.06f * Unit(hash, 0)) * (0.55f + 0.45f * grow);
                    buffer[count++] = new Mound
                    {
                        along = (a + b) * 0.5f + (Unit(hash, 8) - 0.5f) * 0.04f,
                        across = foot - 0.35f * halfAcross,
                        halfAlong = (b - a) * 0.5f + (0.07f + 0.06f * Unit(hash, 16)) * (0.6f + 0.4f * grow),
                        halfAcross = halfAcross,
                        alpha = 0.45f + 0.55f * grow,
                        shade = 0.93f + 0.10f * Unit(hash, 24),
                        tile = StampPlan.MoundFirst + (int)((hash >> 4) % (uint)StampPlan.MoundCount),
                        flip = (hash & 1U) != 0U,
                    };
                }
                k = end + 1;
            }
            return count;
        }

        private static bool Stands(byte value, byte least, float acrossCells, float stand)
        {
            return value != FootProfile.None && (value - least) / 254f * acrossCells <= stand;
        }

        private static float Unit(uint hash, int shift)
        {
            return ((hash >> shift) & 0xFFU) / 256f;
        }

        private static float Smooth(float from, float to, float value)
        {
            float t = (value - from) / (to - from);
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * (3f - 2f * t);
        }
    }
}
