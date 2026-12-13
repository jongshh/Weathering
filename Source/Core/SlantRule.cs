using System;

namespace Weathering.Core
{
    internal struct SlantEdge
    {
        public float ax, az, bx, bz;
        public float nx, nz;
        public float depth;
        public float reachA, reachB;
        public int owner;
    }

    internal sealed class SlantIndex
    {
        internal int minX, minZ, width, height;
        private int[] start = new int[1];
        private int[] items = new int[0];

        internal void Build(float[] boxes, int count, int minX, int minZ, int width, int height)
        {
            this.minX = minX;
            this.minZ = minZ;
            this.width = width;
            this.height = height;
            int cells = width * height;
            if (start.Length < cells + 2) start = new int[cells + 2];
            Array.Clear(start, 0, cells + 2);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int q = 0; q < count; q++)
                {
                    int x0 = Math.Max(0, (int)Math.Floor(boxes[q * 4]) - minX), x1 = Math.Min(width - 1, (int)Math.Floor(boxes[q * 4 + 2]) - minX);
                    int z0 = Math.Max(0, (int)Math.Floor(boxes[q * 4 + 1]) - minZ), z1 = Math.Min(height - 1, (int)Math.Floor(boxes[q * 4 + 3]) - minZ);
                    for (int z = z0; z <= z1; z++)
                    {
                        for (int x = x0; x <= x1; x++)
                        {
                            int cell = z * width + x;
                            if (pass == 0) start[cell + 2]++;
                            else items[start[cell + 1]++] = q;
                        }
                    }
                }
                if (pass == 1) break;
                for (int i = 2; i <= cells + 1; i++) start[i] += start[i - 1];
                if (items.Length < start[cells + 1]) items = new int[Math.Max(start[cells + 1], items.Length * 2)];
            }
        }

        internal void At(float x, float z, out int from, out int to)
        {
            int cx = (int)Math.Floor(x) - minX, cz = (int)Math.Floor(z) - minZ;
            if (cx < 0 || cz < 0 || cx >= width || cz >= height)
            {
                from = to = 0;
                return;
            }
            int cell = cz * width + cx;
            from = start[cell];
            to = start[cell + 1];
        }

        internal int Item(int i) { return items[i]; }
    }

    internal static class SlantRule
    {
        internal const float MinLength = 0.3f;
        internal const float Out = 0.03f;
        internal const int Samples = 8;
        internal const float Mitre = 0.41421356f;
        internal const float SideOut = 0.15f, CornerOut = 0.2f;

        private static readonly float[] Depths = { 0.5f, 0.35f, 0.25f, 0.15f };

        internal struct Cells
        {
            public int minX, minZ, width, height;
            public bool[] wall;

            public bool At(float x, float z)
            {
                int cx = (int)Math.Floor(x) - minX, cz = (int)Math.Floor(z) - minZ;
                if (cx < 0 || cz < 0 || cx >= width || cz >= height) return false;
                return wall[cz * width + cx];
            }
        }

        internal static void Boxes(float[] quads, int count, float[] boxes)
        {
            for (int q = 0; q < count; q++)
            {
                int at = q * 8;
                float x0 = quads[at], x1 = x0, z0 = quads[at + 1], z1 = z0;
                for (int k = 1; k < 4; k++)
                {
                    float x = quads[at + 2 * k], z = quads[at + 2 * k + 1];
                    if (x < x0) x0 = x;
                    if (x > x1) x1 = x;
                    if (z < z0) z0 = z;
                    if (z > z1) z1 = z;
                }
                boxes[q * 4] = x0;
                boxes[q * 4 + 1] = z0;
                boxes[q * 4 + 2] = x1;
                boxes[q * 4 + 3] = z1;
            }
        }

        internal static bool Inside(float[] quads, int q, float x, float z)
        {
            int at = q * 8;
            bool plus = false, minus = false;
            float area = 0f;
            for (int k = 0; k < 4; k++)
            {
                int a = at + 2 * k, b = at + 2 * ((k + 1) & 3);
                float ex = quads[b] - quads[a], ez = quads[b + 1] - quads[a + 1];
                float cross = ex * (z - quads[a + 1]) - ez * (x - quads[a]);
                if (cross > 0f) plus = true;
                else if (cross < 0f) minus = true;
                area += quads[a] * quads[b + 1] - quads[b] * quads[a + 1];
            }
            if (area < 0f) area = -area;
            return area > 0.0002f && !(plus && minus);
        }

        internal static bool Covered(float[] quads, float[] boxes, SlantIndex index, float x, float z, int but = -1)
        {
            int from, to;
            index.At(x, z, out from, out to);
            for (int i = from; i < to; i++)
            {
                int q = index.Item(i);
                if (q == but) continue;
                int box = q * 4;
                if (x < boxes[box] || x > boxes[box + 2] || z < boxes[box + 1] || z > boxes[box + 3]) continue;
                if (Inside(quads, q, x, z)) return true;
            }
            return false;
        }

        internal static int CoveredSides(float[] quads, float[] boxes, SlantIndex index, int cellX, int cellZ)
        {
            int covered = 0;
            for (int side = 0; side < 4; side++)
            {
                int hits = 0;
                for (int i = 0; i < 3; i++)
                {
                    float along = 0.25f + 0.25f * i, x, z;
                    switch (side)
                    {
                        case 0: x = cellX + along; z = cellZ + 1f + SideOut; break;
                        case 1: x = cellX + 1f + SideOut; z = cellZ + along; break;
                        case 2: x = cellX + along; z = cellZ - SideOut; break;
                        default: x = cellX - SideOut; z = cellZ + along; break;
                    }
                    if (Covered(quads, boxes, index, x, z)) hits++;
                }
                if (hits >= 2) covered |= 1 << side;
            }
            for (int corner = 0; corner < 4; corner++)
            {
                float px, pz;
                WallBandPlan.CornerPoint(corner, out px, out pz);
                float x = cellX + px + (px > 0.5f ? CornerOut : -CornerOut), z = cellZ + pz + (pz > 0.5f ? CornerOut : -CornerOut);
                if (Covered(quads, boxes, index, x, z)) covered |= 16 << corner;
            }
            return covered;
        }

        internal static int Edges(float[] quads, int[] owners, float[] boxes, int count, SlantIndex index, Cells cells, SlantEdge[] edges)
        {
            int found = 0;
            for (int q = 0; q < count && found < edges.Length; q++)
            {
                int at = q * 8;
                float midX = (quads[at] + quads[at + 2] + quads[at + 4] + quads[at + 6]) * 0.25f;
                float midZ = (quads[at + 1] + quads[at + 3] + quads[at + 5] + quads[at + 7]) * 0.25f;
                for (int k = 0; k < 4 && found < edges.Length; k++)
                {
                    int a = at + 2 * k, b = at + 2 * ((k + 1) & 3);
                    float ax = quads[a], az = quads[a + 1], dx = quads[b] - ax, dz = quads[b + 1] - az;
                    float length = (float)Math.Sqrt(dx * dx + dz * dz);
                    if (length < MinLength) continue;
                    float ux = dx / length, uz = dz / length;
                    float nx = uz, nz = -ux;
                    if (nx * (midX - ax) + nz * (midZ - az) > 0f) { nx = -nx; nz = -nz; }
                    int from = -1;
                    for (int i = 0; i <= Samples && found < edges.Length; i++)
                    {
                        bool open = false;
                        if (i < Samples)
                        {
                            float t = (i + 0.5f) / Samples;
                            float px = ax + dx * t, pz = az + dz * t;
                            open = !cells.At(px, pz) && !cells.At(px + nx * Out, pz + nz * Out)
                                && !Covered(quads, boxes, index, px + nx * Out, pz + nz * Out, q);
                        }
                        if (open)
                        {
                            if (from < 0) from = i;
                            continue;
                        }
                        if (from < 0) continue;
                        float t0 = from / (float)Samples, t1 = i / (float)Samples;
                        from = -1;
                        if ((t1 - t0) * length < MinLength) continue;
                        var edge = new SlantEdge
                        {
                            ax = ax + dx * t0, az = az + dz * t0, bx = ax + dx * t1, bz = az + dz * t1,
                            nx = nx, nz = nz, owner = owners[q],
                        };
                        if (ux < -0.0001f || (Math.Abs(ux) <= 0.0001f && uz < 0f))
                        {
                            float sx = edge.ax, sz = edge.az;
                            edge.ax = edge.bx; edge.az = edge.bz;
                            edge.bx = sx; edge.bz = sz;
                        }
                        edges[found++] = edge;
                    }
                }
            }
            found = Merge(edges, found);
            for (int i = 0; i < found; i++) Deepen(ref edges[i], edges, found, i, quads, boxes, index, cells);
            int kept = 0;
            for (int i = 0; i < found; i++)
                if (edges[i].depth > 0f) edges[kept++] = edges[i];
            return kept;
        }

        internal const float SameLine = 0.08f;

        private static int Merge(SlantEdge[] edges, int count)
        {
            bool again = true;
            while (again)
            {
                again = false;
                for (int i = 0; i < count && !again; i++)
                {
                    for (int j = i + 1; j < count && !again; j++)
                    {
                        SlantEdge a = edges[i], b = edges[j];
                        if (a.nx * b.nx + a.nz * b.nz < 0.999f) continue;
                        float further = (b.ax - a.ax) * a.nx + (b.az - a.az) * a.nz;
                        if (Math.Abs(further) > SameLine) continue;
                        float ux = -a.nz, uz = a.nx;
                        if (ux * (a.bx - a.ax) + uz * (a.bz - a.az) < 0f) { ux = -ux; uz = -uz; }
                        float a0 = 0f, a1 = ux * (a.bx - a.ax) + uz * (a.bz - a.az);
                        float b0 = ux * (b.ax - a.ax) + uz * (b.az - a.az), b1 = ux * (b.bx - a.ax) + uz * (b.bz - a.az);
                        if (b0 > a1 + 0.02f || b1 < a0 - 0.02f) continue;
                        float low = Math.Min(a0, b0), high = Math.Max(a1, b1);
                        var merged = a;
                        float baseX = a.ax + (further > 0f ? a.nx * further : 0f), baseZ = a.az + (further > 0f ? a.nz * further : 0f);
                        merged.bx = baseX + ux * high; merged.bz = baseZ + uz * high;
                        merged.ax = baseX + ux * low; merged.az = baseZ + uz * low;
                        merged.owner = Math.Min(a.owner, b.owner);
                        edges[i] = merged;
                        edges[j] = edges[count - 1];
                        count--;
                        again = true;
                    }
                }
            }
            return count;
        }

        private static bool Solid(float[] quads, float[] boxes, SlantIndex index, Cells cells, float x, float z)
        {
            return cells.At(x, z) || Covered(quads, boxes, index, x, z);
        }

        private static void Deepen(ref SlantEdge edge, SlantEdge[] edges, int found, int self, float[] quads, float[] boxes, SlantIndex index, Cells cells)
        {
            float dx = edge.bx - edge.ax, dz = edge.bz - edge.az;
            float length = (float)Math.Sqrt(dx * dx + dz * dz);
            float ux = dx / length, uz = dz / length;
            float depth = 0f;
            for (int d = 0; d < Depths.Length && depth == 0f; d++)
            {
                bool under = true;
                for (int i = 0; i < 3 && under; i++)
                {
                    float t = 0.2f + 0.3f * i;
                    under = Solid(quads, boxes, index, cells, edge.ax + dx * t - edge.nx * Depths[d], edge.az + dz * t - edge.nz * Depths[d]);
                }
                if (under) depth = Depths[d];
            }
            for (int j = 0; j < found && depth > 0f; j++)
            {
                if (j == self) continue;
                SlantEdge other = edges[j];
                if (other.nx * edge.nx + other.nz * edge.nz > -0.9f) continue;
                float behind = -((other.ax - edge.ax) * edge.nx + (other.az - edge.az) * edge.nz);
                if (behind <= 0.05f || behind >= 2f * depth) continue;
                float o0 = (other.ax - edge.ax) * ux + (other.az - edge.az) * uz, o1 = (other.bx - edge.ax) * ux + (other.bz - edge.az) * uz;
                if (Math.Max(o0, o1) < 0f || Math.Min(o0, o1) > length) continue;
                depth = behind * 0.5f;
            }
            edge.depth = depth;
            if (depth <= 0f) return;
            float more = depth * Mitre;
            float inAx = edge.ax - edge.nx * depth, inAz = edge.az - edge.nz * depth;
            float inBx = edge.bx - edge.nx * depth, inBz = edge.bz - edge.nz * depth;
            if (Solid(quads, boxes, index, cells, inAx - ux * more, inAz - uz * more) && Solid(quads, boxes, index, cells, inAx - ux * more * 0.5f, inAz - uz * more * 0.5f))
                edge.reachA = more;
            if (Solid(quads, boxes, index, cells, inBx + ux * more, inBz + uz * more) && Solid(quads, boxes, index, cells, inBx + ux * more * 0.5f, inBz + uz * more * 0.5f))
                edge.reachB = more;
        }

        internal static int SideOf(float nx, float nz)
        {
            if (Math.Abs(nz) >= Math.Abs(nx) * 0.9f) return nz > 0f ? 0 : 2;
            return nx > 0f ? 1 : 3;
        }

        internal static int LineOf(SlantEdge edge)
        {
            float offset = edge.ax * edge.nx + edge.az * edge.nz;
            return (int)Math.Floor(offset * 4f + 0.5f) * 7 + SideOf(edge.nx, edge.nz) + 1000003;
        }
    }
}
