using System.Collections.Generic;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Sources
{
    internal static class LinkTiles
    {
        internal const int MaxSide = 2048;

        private const ulong All = ulong.MaxValue;

        private static readonly Dictionary<Graphic, Texture> atlases = new Dictionary<Graphic, Texture>();
        private static readonly Dictionary<Texture, ulong> reached = new Dictionary<Texture, ulong>();
        private static readonly HashSet<Texture> asked = new HashSet<Texture>();
        private static readonly Queue<Texture> line = new Queue<Texture>();

        internal static int Read, Unread;
        internal static double LongestMs;

        internal static bool Pending { get { return line.Count > 0; } }

        private static Texture AtlasOf(Graphic_Linked linked, Building building)
        {
            Texture texture;
            if (atlases.TryGetValue(linked, out texture)) return texture;
            Material material = linked.MatSingleFor(building);
            texture = material != null ? material.mainTexture : null;
            atlases[linked] = texture;
            return texture;
        }

        internal static bool Known(Graphic_Linked linked, Building building)
        {
            Texture texture = AtlasOf(linked, building);
            if (texture == null || reached.ContainsKey(texture)) return true;
            if (asked.Add(texture)) line.Enqueue(texture);
            return false;
        }

        internal static int Reached(Graphic_Linked linked, Building building, int links)
        {
            Texture texture = AtlasOf(linked, building);
            ulong sides;
            if (texture == null || !reached.TryGetValue(texture, out sides)) return 15;
            return LinkTileRule.Sides(sides, links);
        }

        internal static bool ReadOne()
        {
            if (line.Count == 0) return false;
            Texture texture = line.Dequeue();
            reached[texture] = Measure(texture as Texture2D);
            return true;
        }

        private static ulong Measure(Texture2D texture)
        {
            if (texture == null || texture.width > MaxSide || texture.height > MaxSide || texture.width < 16 || texture.height < 16)
            {
                Unread++;
                return All;
            }
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            string path;
            MapImage image = PixelReader.TryRead(texture, out path);
            if (image == null)
            {
                Unread++;
                return All;
            }
            ulong sides = LinkTileRule.Reached(image.Rgba, image.Width, image.Height);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (ms > LongestMs) LongestMs = ms;
            Read++;
            return sides;
        }
    }
}
