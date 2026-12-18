using System;

namespace Weathering.Core
{
    internal static class IvyLeafGenerator
    {
        internal const int Version = 1;

        internal const int Grids = 3;
        internal const int PixelsPerCell = 96;
        internal static readonly int[] TileCells = { 13, 9, 11 };
        internal static readonly int[] Nodes = { 68, 40, 40 };
        internal static readonly float[] Salt = { 238.306f, 299.372f, 229.275f };
        internal static readonly float[] ShiftX = { 0.37f, 5.61f, 9.17f };
        internal static readonly float[] ShiftY = { 0.11f, 2.83f, 7.49f };
        internal static readonly int[][] BendTurns = { new[] { 25, 66, 31, 57 }, new[] { 15, 39, 18, 34 }, new[] { 15, 39, 18, 34 } };
        internal static readonly int[] ClumpCells = { 15, 10, 13 };

        internal const float InsideLow = -0.10f, InsideHigh = 0.30f;
        internal const float StemLow = -0.04f, StemHigh = 0.72f;
        internal const float StemHalf = 0.0075f;

        internal static int Side(int grid)
        {
            return TileCells[grid] * PixelsPerCell;
        }

        internal static float PerCell(int grid)
        {
            return Nodes[grid] / (float)TileCells[grid];
        }

        internal static float Bend(int grid, int which)
        {
            return (float)(2.0 * Math.PI * BendTurns[grid][which] / Nodes[grid]);
        }

        internal static float Fract(float x)
        {
            return x - (float)Math.Floor(x);
        }

        internal static void Hash22(float px, float py, out float hx, out float hy)
        {
            float qx = Fract(px * 0.1031f), qy = Fract(py * 0.1030f), qz = Fract(px * 0.0973f);
            float d = qx * (qy + 33.33f) + qy * (qz + 33.33f) + qz * (qx + 33.33f);
            qx += d; qy += d; qz += d;
            hx = Fract((qx + qy) * qz) * 2f - 1f;
            hy = Fract((qx + qz) * qy) * 2f - 1f;
        }

        internal static float Hash12(float px, float py)
        {
            float qx = Fract(px * 0.1031f), qy = Fract(py * 0.1031f), qz = qx;
            float d = qx * (qy + 33.33f) + qy * (qz + 33.33f) + qz * (qx + 33.33f);
            qx += d; qy += d; qz += d;
            return Fract((qx + qy) * qz);
        }

        internal static float SlowNoise(float px, float py, int period)
        {
            float ix = (float)Math.Floor(px), iy = (float)Math.Floor(py);
            float fx = px - ix, fy = py - iy;
            float ux = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f), uy = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float x0 = Wrap(ix, period), y0 = Wrap(iy, period), x1 = Wrap(ix + 1f, period), y1 = Wrap(iy + 1f, period);
            float hx, hy;
            Hash22(x0, y0, out hx, out hy);
            float a = hx * fx + hy * fy;
            Hash22(x1, y0, out hx, out hy);
            float b = hx * (fx - 1f) + hy * fy;
            Hash22(x0, y1, out hx, out hy);
            float c = hx * fx + hy * (fy - 1f);
            Hash22(x1, y1, out hx, out hy);
            float d = hx * (fx - 1f) + hy * (fy - 1f);
            float v = 0.5f + 0.75f * Lerp(Lerp(a, b, ux), Lerp(c, d, ux), uy);
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }

        private static float Wrap(float i, int period)
        {
            if (period <= 0) return i;
            float m = i - period * (float)Math.Floor(i / period);
            return m;
        }

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        private static float Smooth(float a, float b, float x)
        {
            float t = (x - a) / (b - a);
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * (3f - 2f * t);
        }

        internal sealed class Tile
        {
            internal int grid, n;
            internal float perCell;
            internal float[] nodeX, nodeY;
            internal bool[] grows;
            internal float[] alongX, alongY, length, half, order;
            internal bool[] stemRight, stemUp;
        }

        internal static Tile MakeTile(int grid)
        {
            int n = Nodes[grid];
            float salt = Salt[grid];
            float perCell = PerCell(grid);
            float clumpScale = ClumpCells[grid] / (float)TileCells[grid];
            var t = new Tile
            {
                grid = grid, n = n, perCell = perCell,
                nodeX = new float[n * n], nodeY = new float[n * n],
                grows = new bool[n * n * 3], alongX = new float[n * n * 3], alongY = new float[n * n * 3],
                length = new float[n * n * 3], half = new float[n * n * 3], order = new float[n * n * 3],
                stemRight = new bool[n * n], stemUp = new bool[n * n],
            };
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int i = x + y * n;
                    float kx = x + salt, ky = y + salt;
                    float hx, hy;
                    Hash22(kx, ky, out hx, out hy);
                    t.nodeX[i] = 0.5f + 0.26f * hx;
                    t.nodeY[i] = 0.5f + 0.26f * hy;
                    float placeX = (x + t.nodeX[i] - ShiftX[grid]) / perCell, placeY = (y + t.nodeY[i] - ShiftY[grid]) / perCell;
                    float leafy = Lerp(0.30f, 1.0f, Smooth(0.38f, 0.62f, SlowNoise(placeX * clumpScale + salt, placeY * clumpScale + 3.9f, ClumpCells[grid])));
                    float turn = 6.2832f * Hash12(kx * 1.37f + 3.1f, ky * 1.37f + 3.1f);
                    for (int k = 0; k < 3; k++)
                    {
                        int j = i * 3 + k;
                        float lx = kx + 17.3f * k, ly = ky + 17.3f * k;
                        t.grows[j] = Hash12(lx + 77.7f, ly + 77.7f) <= leafy * (k == 0 ? 1.0f : k == 1 ? 0.80f : 0.55f);
                        float way = turn + 2.094f * k + 1.1f * (Hash12(lx + 2.9f, ly + 2.9f) - 0.5f);
                        t.alongX[j] = (float)Math.Cos(way);
                        t.alongY[j] = (float)Math.Sin(way);
                        t.length[j] = 0.36f + 0.18f * Hash12(lx + 9.7f, ly + 9.7f);
                        t.half[j] = t.length[j] * (0.42f + 0.08f * Hash12(lx + 21.3f, ly + 21.3f));
                        t.order[j] = Hash12(lx + 5.5f, ly + 5.5f);
                    }
                    t.stemRight[i] = Hash12(x * 1.91f + salt + 13.7f, y * 1.91f + salt + 13.7f) <= 0.42f;
                    t.stemUp[i] = Hash12(x * 1.91f + salt + 27.4f, y * 1.91f + salt + 27.4f) <= 0.42f;
                }
            }
            return t;
        }

        private static int Mod(int i, int n)
        {
            int m = i % n;
            return m < 0 ? m + n : m;
        }

        internal static void Bent(int grid, float placeX, float placeY, out float qx, out float qy)
        {
            float perCell = PerCell(grid), salt = Salt[grid];
            float fx = placeX * perCell + ShiftX[grid], fy = placeY * perCell + ShiftY[grid];
            qx = fx + 0.10f * (float)Math.Sin(fy * Bend(grid, 0) + salt) + 0.045f * (float)Math.Sin(fy * Bend(grid, 1) + salt * 2.3f);
            qy = fy + 0.10f * (float)Math.Sin(fx * Bend(grid, 2) + salt * 1.7f) + 0.045f * (float)Math.Sin(fx * Bend(grid, 3) + salt);
        }

        internal static void At(Tile t, float qx, float qy, out float top, out float deepest, out float stem, out int which)
        {
            int n = t.n;
            int bx = (int)Math.Floor(qx - 0.5f), by = (int)Math.Floor(qy - 0.5f);
            float topOrder = -1f, topInside = 0f, deep = 0f, near = float.NegativeInfinity;
            int topWhich = 0, nearWhich = 0;
            bool covered = false;
            for (int i = 0; i < 4; i++)
            {
                int idx = bx + (i & 1), idy = by + (i >> 1);
                int node = Mod(idx, n) + Mod(idy, n) * n;
                float dx = qx - (idx + t.nodeX[node]), dy = qy - (idy + t.nodeY[node]);
                for (int k = 0; k < 3; k++)
                {
                    int j = node * 3 + k;
                    if (!t.grows[j]) continue;
                    float ax = t.alongX[j], ay = t.alongY[j];
                    float lx = dx * ax + dy * ay - 0.03f, ly = -dx * ay + dy * ax;
                    float u = 2f * lx / t.length[j] - 1f;
                    float alY = Math.Abs(ly);
                    float inside = Math.Abs(u) < 1f
                        ? t.half[j] * (float)Math.Sqrt(1f - u * u) * (1f - 0.15f * u) - alY
                        : -alY - (Math.Abs(u) - 1f) * 0.5f * t.length[j];
                    int code = (idx & 3) | ((idy & 3) << 2) | (k << 4);
                    if (inside > 0f)
                    {
                        covered = true;
                        if (inside > deep) deep = inside;
                        if (t.order[j] > topOrder)
                        {
                            topOrder = t.order[j];
                            topInside = inside;
                            topWhich = code;
                        }
                    }
                    else if (inside > near)
                    {
                        near = inside;
                        nearWhich = code;
                    }
                }
            }
            if (covered)
            {
                top = topInside;
                deepest = deep;
                which = topWhich;
            }
            else
            {
                top = deepest = float.IsNegativeInfinity(near) ? InsideLow : near;
                which = nearWhich;
            }

            int cx = (int)Math.Floor(qx), cy = (int)Math.Floor(qy);
            int self = Mod(cx, n) + Mod(cy, n) * n;
            float sx = cx + t.nodeX[self], sy = cy + t.nodeY[self];
            float away = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                int ox = cx + (i == 0 ? 1 : i == 2 ? -1 : 0), oy = cy + (i == 1 ? 1 : i == 3 ? -1 : 0);
                int other = Mod(ox, n) + Mod(oy, n) * n;
                bool has = i == 0 ? t.stemRight[self] : i == 1 ? t.stemUp[self] : i == 2 ? t.stemRight[other] : t.stemUp[other];
                if (!has) continue;
                float ex = ox + t.nodeX[other], ey = oy + t.nodeY[other];
                float rx = ex - sx, ry = ey - sy, fx = qx - sx, fy = qy - sy;
                float s = (fx * rx + fy * ry) / (rx * rx + ry * ry);
                s = s < 0f ? 0f : s > 1f ? 1f : s;
                float px = fx - rx * s, py = fy - ry * s;
                float d = (float)Math.Sqrt(px * px + py * py);
                if (d < away) away = d;
            }
            stem = away - StemHalf * t.perCell;
        }

        internal static byte ToByte(float value, float low, float high)
        {
            float t = (value - low) / (high - low);
            return (byte)(t <= 0f ? 0 : t >= 1f ? 255 : (int)(t * 255f + 0.5f));
        }

        internal static float FromByte(byte value, float low, float high)
        {
            return low + (high - low) * value / 255f;
        }

        internal static MapImage Generate(int grid)
        {
            Tile t = MakeTile(grid);
            int side = Side(grid);
            var image = new MapImage(side, side);
            float perCell = t.perCell, salt = Salt[grid];
            var flatX = new float[side];
            var flatY = new float[side];
            var moveX = new float[side];
            var moveY = new float[side];
            for (int i = 0; i < side; i++)
            {
                float place = (i + 0.5f) / PixelsPerCell;
                float fx = place * perCell + ShiftX[grid], fy = place * perCell + ShiftY[grid];
                flatX[i] = fx;
                flatY[i] = fy;
                moveX[i] = 0.10f * (float)Math.Sin(fy * Bend(grid, 0) + salt) + 0.045f * (float)Math.Sin(fy * Bend(grid, 1) + salt * 2.3f);
                moveY[i] = 0.10f * (float)Math.Sin(fx * Bend(grid, 2) + salt * 1.7f) + 0.045f * (float)Math.Sin(fx * Bend(grid, 3) + salt);
            }
            byte[] rgba = image.Rgba;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    float top, deepest, stem;
                    int which;
                    At(t, flatX[x] + moveX[y], flatY[y] + moveY[x], out top, out deepest, out stem, out which);
                    int o = (y * side + x) * 4;
                    rgba[o] = ToByte(top, InsideLow, InsideHigh);
                    rgba[o + 1] = ToByte(deepest, InsideLow, InsideHigh);
                    rgba[o + 2] = ToByte(stem, StemLow, StemHigh);
                    rgba[o + 3] = (byte)which;
                }
            }
            return image;
        }
    }
}
