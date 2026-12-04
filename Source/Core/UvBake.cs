using System;

namespace Weathering.Core
{
    internal static class UvBake
    {
        internal static void Apply(float u, float v, float scaleX, float scaleY, float offsetX, float offsetY, out float bakedU, out float bakedV)
        {
            bakedU = u * scaleX + offsetX;
            bakedV = v * scaleY + offsetY;
        }

        internal static void TilePoint(AtlasLayout layout, int index, float localX, float localY, out float u, out float v)
        {
            int col = index % layout.cols;
            int row = index / layout.cols;
            u = col * layout.cell + layout.padding + localX * layout.content;
            v = row * layout.cell + layout.padding + localY * layout.content;
        }

        internal static bool Spans(float min, float max, float tileMin, float tileMax)
        {
            float size = tileMax - tileMin;
            if (!(size > 0f)) return false;
            float slack = size * 0.1f;
            return Math.Abs(min - tileMin) <= slack && Math.Abs(max - tileMax) <= slack;
        }

        internal static int TileAt(AtlasLayout layout, float u, float v)
        {
            int col = (int)(u / layout.cell);
            int row = (int)(v / layout.cell);
            if (u < 0f || v < 0f || col >= layout.cols || row >= layout.rows) return -1;
            return row * layout.cols + col;
        }
    }
}
