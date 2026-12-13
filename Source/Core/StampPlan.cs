namespace Weathering.Core
{
    internal struct Stamp
    {
        public int tile;
        public int turns;
        public bool flip;
        public int channel;
        public float alpha;
        public float shade;
    }

    internal static class StampPlan
    {
        internal const int Max = 56;

        internal const int EdgeFirst = 0, EdgeCount = 12;
        internal const int CornerFirst = 12, CornerCount = 6;
        internal const int ThickFirst = 18, ThickCount = 6;
        internal const int SeepFirst = 24, SeepCount = 6;
        internal const int RustCrustFirst = 30, RustCrustCount = 12;
        internal const int FloorMossFirst = 42, FloorMossCount = 6;
        internal const int FloorStainFirst = 48, FloorStainCount = 6;
        internal const int SootFirst = 54, SootCount = 6;
        internal const int DustEdgeFirst = 60, DustEdgeCount = 6;
        internal const int DustCornerFirst = 66, DustCornerCount = 3;
        internal const int FloorDustFirst = 69, FloorDustCount = 3;
        internal const int MoundFirst = 72, MoundCount = 4;
        internal const int TileCount = 76;
        internal const int IvyShift = 160;
        internal const int IvyEdgeFirst = EdgeFirst + IvyShift, IvyCornerFirst = CornerFirst + IvyShift, IvyThickFirst = ThickFirst + IvyShift;
        internal const int IvyFloorFirst = FloorMossFirst + IvyShift;
        internal const int IvyCoverFirst = 208, IvyCoverStages = 3, IvyCoverEach = 4;
        internal const int CoverMax = 3;
        internal const float CoverFrom = 0.30f, CoverSpread = 0.16f;

        internal static bool IsIvyCoverTile(int tile)
        {
            return tile >= IvyCoverFirst && tile < IvyCoverFirst + IvyCoverStages * IvyCoverEach;
        }

        internal static int BuildCover(float ivy, int seed, Stamp[] buffer)
        {
            int count = 0;
            for (int stage = 0; stage < IvyCoverStages; stage++)
            {
                uint h = Hash.Mix(seed, 860 + stage);
                float threshold = (stage == 0 ? CoverFrom : stage == 1 ? 0.52f : 0.74f) + CoverSpread * Hash.Unit(h);
                count = Add(buffer, count, IvyCoverFirst + stage * IvyCoverEach + Pick(h, IvyCoverEach), Turns(h), Bit(h, 16), Channel.Ivy, ivy, threshold, h);
            }
            return count;
        }

        internal const float IvyReach = 0.22f;

        internal static bool Reaches(int tile)
        {
            return IsIvyCoverTile(tile) || (tile >= IvyEdgeFirst && tile < IvyThickFirst + ThickCount);
        }

        internal static AtlasLayout Layout
        {
            get { return new AtlasLayout { cols = 16, rows = 16, cell = 0.0625f, padding = 4f / 2048f, content = 120f / 2048f }; }
        }

        private const float FadeSpan = 0.03f;
        private const float FadeFloor = 0.45f;

        internal static int Build(int exposed, float moss, float grime, float rust, int seed, Stamp[] buffer)
        {
            return Build(exposed, moss, grime, rust, 0f, seed, buffer);
        }

        internal static int Build(int exposed, float moss, float grime, float rust, float dust, int seed, Stamp[] buffer)
        {
            return Build(exposed, moss, grime, rust, dust, 0f, seed, buffer);
        }

        internal static int Build(int exposed, float moss, float grime, float rust, float dust, float ivy, int seed, Stamp[] buffer)
        {
            int count = 0;

            if (grime > 0f)
            {
                for (int side = 0; side < 4; side++)
                {
                    if ((exposed & (1 << side)) == 0) continue;
                    uint h = Hash.Mix(seed, 110 + side);
                    count = Add(buffer, count, SeepFirst + Pick(h, SeepCount), side, Bit(h, 16), Channel.Grime, grime, 0.30f + 0.60f * Hash.Unit(h), h);
                }
            }

            if (rust > 0f)
            {
                for (int side = 0; side < 4; side++)
                {
                    if ((exposed & (1 << side)) == 0) continue;
                    uint h = Hash.Mix(seed, 310 + side);
                    count = Add(buffer, count, RustCrustFirst + Pick(h, RustCrustCount), side, Bit(h, 16), Channel.Rust, rust, 0.10f + 0.70f * Hash.Unit(h), h);
                }
            }

            if (dust > 0f)
            {
                for (int side = 0; side < 4; side++)
                {
                    if ((exposed & (1 << side)) == 0) continue;
                    uint h = Hash.Mix(seed, 400 + side);
                    int first = Pick(h, DustEdgeCount);
                    count = Add(buffer, count, DustEdgeFirst + first, side, Bit(h, 16), Channel.Dust, dust, 0.08f + 0.55f * Hash.Unit(h), h);
                    uint h1 = Hash.Mix(seed, 410 + side);
                    int second = (first + 1 + Pick(h1, DustEdgeCount - 1)) % DustEdgeCount;
                    count = Add(buffer, count, DustEdgeFirst + second, side, Bit(h1, 16), Channel.Dust, dust, 0.50f + 0.40f * Hash.Unit(h1), h1);
                }
                for (int corner = 0; corner < 4; corner++)
                {
                    int a = 1 << ((corner + 3) % 4);
                    int b = 1 << corner;
                    if ((exposed & a) == 0 || (exposed & b) == 0) continue;
                    uint h = Hash.Mix(seed, 420 + corner);
                    count = Add(buffer, count, DustCornerFirst + Pick(h, DustCornerCount), corner, false, Channel.Dust, dust, 0.20f + 0.55f * Hash.Unit(h), h);
                }
            }

            if (moss > 0f)
            {
                count = Rim(buffer, count, exposed, moss, seed, 200, Channel.Moss,
                    EdgeFirst, EdgeCount, ThickFirst, ThickCount, CornerFirst, CornerCount);
            }
            if (ivy > 0f)
            {
                count = Rim(buffer, count, exposed, ivy, seed, 800, Channel.Ivy,
                    IvyEdgeFirst, EdgeCount, IvyThickFirst, ThickCount, IvyCornerFirst, CornerCount);
            }
            return count;
        }

        internal const int SootMax = 2;

        internal static int BuildSoot(int side, float soot, int seed, Stamp[] buffer)
        {
            if (!(soot > 0f)) return 0;
            int count = 0;
            uint h = Hash.Mix(seed, 500 + (side & 3));
            int first = Pick(h, SootCount);
            count = Add(buffer, count, SootFirst + first, side & 3, Bit(h, 16), Channel.Soot, soot, 0.10f + 0.45f * Hash.Unit(h), h);
            uint h1 = Hash.Mix(seed, 510 + (side & 3));
            int second = (first + 1 + Pick(h1, SootCount - 1)) % SootCount;
            count = Add(buffer, count, SootFirst + second, side & 3, Bit(h1, 16), Channel.Soot, soot, 0.55f + 0.35f * Hash.Unit(h1), h1);
            return count;
        }

        internal const int FloorMax = 12;

        internal static int BuildFloor(float moss, float grime, int openSides, int seed, Stamp[] buffer)
        {
            return BuildFloor(moss, grime, 0f, openSides, seed, buffer);
        }

        internal static int BuildFloor(float moss, float grime, float dust, int openSides, int seed, Stamp[] buffer)
        {
            return BuildFloor(moss, grime, dust, 0f, openSides, seed, buffer);
        }

        internal static int BuildFloor(float moss, float grime, float dust, float ivy, int openSides, int seed, Stamp[] buffer)
        {
            return BuildFloor(moss, grime, dust, ivy, openSides, seed, buffer, true);
        }

        internal static int BuildFloor(float moss, float grime, float dust, float ivy, int openSides, int seed, Stamp[] buffer, bool inside)
        {
            int count = 0;
            if (dust > 0f)
            {
                uint h = Hash.Mix(seed, 720);
                count = Add(buffer, count, FloorDustFirst + Pick(h, FloorDustCount), Turns(h), Bit(h, 16), Channel.Dust, dust, 0.25f + 1.00f * Hash.Unit(h), h);
            }
            if (grime > 0f)
            {
                uint h = Hash.Mix(seed, 700);
                count = Add(buffer, count, FloorStainFirst + Pick(h, FloorStainCount), Turns(h), Bit(h, 16), Channel.Grime, grime, 0.35f + 1.30f * Hash.Unit(h), h);
            }
            if (moss > 0f)
            {
                uint h = Hash.Mix(seed, 701);
                if (inside) count = Add(buffer, count, FloorMossFirst + Pick(h, FloorMossCount), Turns(h), Bit(h, 16), Channel.Moss, moss, 0.40f + 1.70f * Hash.Unit(h), h);
                for (int side = 0; side < 4; side++)
                {
                    if ((openSides & (1 << side)) == 0) continue;
                    uint e = Hash.Mix(seed, 710 + side);
                    count = Add(buffer, count, EdgeFirst + Pick(e, EdgeCount), side, Bit(e, 16), Channel.Moss, moss, 0.25f + 0.70f * Hash.Unit(e), e);
                }
            }
            if (ivy > 0f)
            {
                uint h = Hash.Mix(seed, 730);
                if (inside) count = Add(buffer, count, IvyFloorFirst + Pick(h, FloorMossCount), Turns(h), Bit(h, 16), Channel.Ivy, ivy, 0.40f + 1.70f * Hash.Unit(h), h);
                for (int side = 0; side < 4; side++)
                {
                    if ((openSides & (1 << side)) == 0) continue;
                    uint e = Hash.Mix(seed, 740 + side);
                    count = Add(buffer, count, IvyEdgeFirst + Pick(e, EdgeCount), side, Bit(e, 16), Channel.Ivy, ivy, 0.25f + 0.70f * Hash.Unit(e), e);
                }
            }
            return count;
        }

        internal const int SkirtMax = 7;

        internal static int BuildSkirt(int side, float moss, float grime, float rust, int seed, Stamp[] buffer)
        {
            return BuildSkirt(side, moss, grime, rust, 0f, seed, buffer);
        }

        internal static int BuildSkirt(int side, float moss, float grime, float rust, float dust, int seed, Stamp[] buffer)
        {
            return BuildSkirt(side, moss, grime, rust, dust, 0f, seed, buffer);
        }

        internal static int BuildSkirt(int side, float moss, float grime, float rust, float dust, float ivy, int seed, Stamp[] buffer)
        {
            int toward = (side + 2) & 3;
            int salt = 600 + (side & 3) * 10;
            int count = 0;
            if (grime > 0f)
            {
                uint h = Hash.Mix(seed, salt);
                count = Add(buffer, count, SeepFirst + Pick(h, SeepCount), toward, Bit(h, 16), Channel.Grime, grime, 0.35f + 0.55f * Hash.Unit(h), h);
            }
            if (rust > 0f)
            {
                uint h = Hash.Mix(seed, salt + 1);
                count = Add(buffer, count, RustCrustFirst + Pick(h, RustCrustCount), toward, Bit(h, 16), Channel.Rust, rust, 0.30f + 0.60f * Hash.Unit(h), h);
            }
            if (dust > 0f)
            {
                uint h = Hash.Mix(seed, salt + 5);
                count = Add(buffer, count, DustEdgeFirst + Pick(h, DustEdgeCount), toward, Bit(h, 16), Channel.Dust, dust, 0.10f + 0.55f * Hash.Unit(h), h);
            }
            if (moss > 0f)
            {
                uint h = Hash.Mix(seed, salt + 2);
                int first = Pick(h, EdgeCount);
                count = Add(buffer, count, EdgeFirst + first, toward, Bit(h, 16), Channel.Moss, moss, 0.15f + 0.65f * Hash.Unit(h), h);
                uint h1 = Hash.Mix(seed, salt + 3);
                int second = (first + 1 + Pick(h1, EdgeCount - 1)) % EdgeCount;
                count = Add(buffer, count, EdgeFirst + second, toward, Bit(h1, 16), Channel.Moss, moss, 0.55f + 0.40f * Hash.Unit(h1), h1);
            }
            if (ivy > 0f)
            {
                uint h = Hash.Mix(seed, salt + 6);
                int first = Pick(h, EdgeCount);
                count = Add(buffer, count, IvyEdgeFirst + first, toward, Bit(h, 16), Channel.Ivy, ivy, 0.15f + 0.65f * Hash.Unit(h), h);
                uint h1 = Hash.Mix(seed, salt + 7);
                int second = (first + 1 + Pick(h1, EdgeCount - 1)) % EdgeCount;
                count = Add(buffer, count, IvyEdgeFirst + second, toward, Bit(h1, 16), Channel.Ivy, ivy, 0.55f + 0.40f * Hash.Unit(h1), h1);
            }
            return count;
        }

        private static int Rim(Stamp[] buffer, int count, int exposed, float amount, int seed, int salt, int channel,
            int edgeFirst, int edgeCount, int thickFirst, int thickCount, int cornerFirst, int cornerCount)
        {
            for (int side = 0; side < 4; side++)
            {
                if ((exposed & (1 << side)) == 0) continue;
                uint h = Hash.Mix(seed, salt + side);
                int first = Pick(h, edgeCount);
                count = Add(buffer, count, edgeFirst + first, side, Bit(h, 16), channel, amount, 0.05f + 0.70f * Hash.Unit(h), h);
                uint h1 = Hash.Mix(seed, salt + 40 + side);
                int second = (first + 1 + Pick(h1, edgeCount - 1)) % edgeCount;
                count = Add(buffer, count, edgeFirst + second, side, Bit(h1, 16), channel, amount, 0.35f + 0.55f * Hash.Unit(h1), h1);
                uint h2 = Hash.Mix(seed, salt + 10 + side);
                count = Add(buffer, count, thickFirst + Pick(h2, thickCount), side, Bit(h2, 16), channel, amount, 0.66f + 0.30f * Hash.Unit(h2), h2);
            }
            for (int corner = 0; corner < 4; corner++)
            {
                int a = 1 << ((corner + 3) % 4);
                int b = 1 << corner;
                if ((exposed & a) == 0 || (exposed & b) == 0) continue;
                uint h = Hash.Mix(seed, salt + 20 + corner);
                count = Add(buffer, count, cornerFirst + Pick(h, cornerCount), corner, false, channel, amount, 0.15f + 0.60f * Hash.Unit(h), h);
            }
            return count;
        }

        private static int Add(Stamp[] buffer, int count, int tile, int turns, bool flip, int channel, float amount, float threshold, uint hash)
        {
            float past = (amount - threshold) / FadeSpan;
            if (past <= 0f || count >= buffer.Length) return count;
            float alpha = past >= 1f ? 1f : FadeFloor + (1f - FadeFloor) * past;
            float unit = (hash & 0xFFU) / 255f;
            float shade = channel == Channel.Rust || channel == Channel.Soot || channel == Channel.Dust ? 0.93f + 0.10f * unit : 0.86f + 0.20f * unit;
            buffer[count] = new Stamp { tile = tile, turns = turns, flip = flip, channel = channel, alpha = alpha, shade = shade };
            return count + 1;
        }

        internal static void CellToTile(Stamp stamp, float x, float z, out float u, out float v)
        {
            switch (stamp.turns & 3)
            {
                case 1: u = 1f - z; v = x; break;
                case 2: u = 1f - x; v = 1f - z; break;
                case 3: u = z; v = 1f - x; break;
                default: u = x; v = z; break;
            }
            if (stamp.flip) u = 1f - u;
        }

        private static int Pick(uint hash, int count)
        {
            return (int)((hash >> 8) % (uint)count);
        }

        private static int Turns(uint hash)
        {
            return (int)((hash >> 12) % 4U);
        }

        private static bool Bit(uint hash, int shift)
        {
            return ((hash >> shift) & 1U) != 0U;
        }
    }
}
