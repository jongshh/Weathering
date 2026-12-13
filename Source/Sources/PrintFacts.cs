using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Sources
{
    internal static class PrintFacts
    {
        private static readonly Dictionary<Type, bool> own = new Dictionary<Type, bool>();
        private static readonly Type[] printArguments = { typeof(SectionLayer) };

        internal static bool PrintsItself(Type type)
        {
            if (type == null) return false;
            bool answer;
            if (own.TryGetValue(type, out answer)) return answer;
            MethodInfo print = DrawScan.Find(type, "Print", printArguments);
            answer = print != null && print.DeclaringType != null && print.DeclaringType.Assembly != typeof(Thing).Assembly;
            own[type] = answer;
            return answer;
        }

        private static readonly Dictionary<Type, bool> graphicOwn = new Dictionary<Type, bool>();
        private static readonly Type[] graphicArguments = { typeof(SectionLayer), typeof(Thing), typeof(float) };

        internal static bool GraphicPrints(Graphic graphic)
        {
            if (graphic == null) return false;
            Type type = graphic.GetType();
            bool answer;
            if (graphicOwn.TryGetValue(type, out answer)) return answer;
            try
            {
                MethodInfo print = DrawScan.Find(type, "Print", graphicArguments);
                answer = print != null && print.DeclaringType != null && print.DeclaringType.Assembly != typeof(Thing).Assembly;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Could not tell how the graphic " + type.FullName + " prints. Walls drawn with it keep the marks of their cells: " + e,
                    0x57630000 ^ type.GetHashCode());
                answer = false;
            }
            graphicOwn[type] = answer;
            return answer;
        }

        private static readonly Dictionary<Type, bool> compOwn = new Dictionary<Type, bool>();

        internal static bool CompPrints(Type type)
        {
            if (type == null) return false;
            bool answer;
            if (compOwn.TryGetValue(type, out answer)) return answer;
            MethodInfo print = DrawScan.Find(type, "PostPrintOnto", printArguments);
            answer = print != null && print.DeclaringType != null && print.DeclaringType.Assembly != typeof(Thing).Assembly;
            compOwn[type] = answer;
            return answer;
        }

        private static readonly Dictionary<Type, bool> outside = new Dictionary<Type, bool>();

        internal static bool HasOutsideComp(ThingWithComps thing)
        {
            List<ThingComp> comps = thing.AllComps;
            if (comps == null) return false;
            for (int i = 0; i < comps.Count; i++)
            {
                Type type = comps[i].GetType();
                bool answer;
                if (!outside.TryGetValue(type, out answer))
                {
                    answer = type.Assembly != typeof(Thing).Assembly;
                    outside[type] = answer;
                }
                if (answer) return true;
            }
            return false;
        }

        private struct Tile
        {
            public float uMin, uMax, vMin, vMax;
            public Texture2D source;
        }

        private static readonly Dictionary<Texture, List<Tile>> pages = new Dictionary<Texture, List<Tile>>();
        private static FieldInfo atlasesField;
        private static int pagesOf = -1;
        private static bool unreadable;

        internal static bool IsPage(Texture texture)
        {
            if (texture == null) return false;
            ReadPages();
            return pages.ContainsKey(texture);
        }

        internal static Texture2D PictureOn(Texture page, float uMin, float uMax, float vMin, float vMax)
        {
            if (page == null) return null;
            ReadPages();
            List<Tile> tiles;
            if (!pages.TryGetValue(page, out tiles)) return null;
            float u = (uMin + uMax) * 0.5f, v = (vMin + vMax) * 0.5f;
            for (int i = 0; i < tiles.Count; i++)
            {
                Tile tile = tiles[i];
                if (u < tile.uMin || u > tile.uMax || v < tile.vMin || v > tile.vMax) continue;
                return UvBake.Spans(uMin, uMax, tile.uMin, tile.uMax) && UvBake.Spans(vMin, vMax, tile.vMin, tile.vMax) ? tile.source : null;
            }
            return null;
        }

        private static void ReadPages()
        {
            if (unreadable) return;
            try
            {
                if (atlasesField == null)
                    atlasesField = typeof(GlobalTextureAtlasManager).GetField("staticTextureAtlases", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                var atlases = atlasesField != null ? atlasesField.GetValue(null) as IList : null;
                if (atlases == null)
                {
                    unreadable = true;
                    Log.Error("[Weathering] The game's texture atlases could not be found. Buildings of mods that print themselves from them get no weathering.");
                    return;
                }
                if (atlases.Count == pagesOf) return;
                pages.Clear();
                for (int a = 0; a < atlases.Count; a++)
                {
                    var atlas = atlases[a] as StaticTextureAtlas;
                    Texture2D page = atlas != null ? atlas.ColorTexture : null;
                    if (page == null) continue;
                    var tiles = new List<Tile>();
                    foreach (object member in atlas.Members)
                    {
                        var source = member as Texture2D;
                        StaticTextureAtlasTile tile;
                        if (source == null || !atlas.TryGetTile(source, out tile) || tile == null) continue;
                        Rect rect = tile.uvRect;
                        bool taken = false;
                        for (int i = 0; i < tiles.Count && !taken; i++)
                            taken = tiles[i].uMin == rect.xMin && tiles[i].vMin == rect.yMin;
                        if (taken) continue;
                        tiles.Add(new Tile { uMin = rect.xMin, uMax = rect.xMax, vMin = rect.yMin, vMax = rect.yMax, source = source });
                    }
                    pages[page] = tiles;
                }
                pagesOf = atlases.Count;
            }
            catch (Exception e)
            {
                unreadable = true;
                pages.Clear();
                Log.Error("[Weathering] The game's texture atlases could not be read. Buildings of mods that print themselves from them get no weathering: " + e);
            }
        }
    }
}
