using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Weathering.Sources
{
    internal static class FloorFacts
    {
        private static readonly Dictionary<TerrainDef, Texture2D> pictures = new Dictionary<TerrainDef, Texture2D>();

        internal static string Identity(Texture2D picture, out string sourcePath)
        {
            sourcePath = null;
            if (picture == null) return null;
            try
            {
                Waylith.Rendering.Texture2D core = picture.CoreTexture;
                sourcePath = core != null ? core.SourcePath : null;
                return (picture.name ?? "") + "|" + picture.width + "|" + picture.height + "|" + picture.mipmapCount + "|" + picture.format
                    + "|" + (sourcePath ?? "") + "|" + RimWorld.VersionControl.CurrentVersionStringWithRev;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Could not tell what the picture of a floor (" + picture.name + ") is called. Its pixels are read every time the game is started: " + e,
                    unchecked((int)0x575D8000 ^ (picture.name ?? "").GetHashCode()));
                sourcePath = null;
                return null;
            }
        }

        internal static Func<TerrainDef, bool> LeftOut;

        internal static bool Weathers(TerrainDef terrain)
        {
            return terrain != null && (terrain.IsFloor || terrain.bridge);
        }

        internal static List<Texture2D> AllPictures()
        {
            var all = new List<Texture2D>();
            var seen = new HashSet<Texture2D>();
            List<TerrainDef> defs = DefDatabase<TerrainDef>.AllDefsListForReading;
            for (int i = 0; i < defs.Count; i++)
            {
                Texture2D picture = Picture(defs[i]);
                if (picture != null && seen.Add(picture)) all.Add(picture);
            }
            return all;
        }

        internal static Texture2D Picture(TerrainDef terrain)
        {
            if (terrain == null) return null;
            Texture2D picture;
            if (pictures.TryGetValue(terrain, out picture)) return picture;
            picture = null;
            try
            {
                if (terrain.graphic == BaseContent.BadGraphic) return null;
                if (terrain.IsFloor && terrain.graphic != null)
                {
                    Shader shader = terrain.Shader;
                    if (shader != null && (shader == ShaderDatabase.TerrainHard || shader == ShaderDatabase.TerrainFade))
                    {
                        Material material = terrain.graphic.MatSingle;
                        picture = material != null ? material.mainTexture as Texture2D : null;
                        if (picture == BaseContent.BadTex) return null;
                    }
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Reading the picture of the floor " + terrain.defName + " failed. Its moss stays as it was: " + e, 0x57610000 + terrain.shortHash);
                picture = null;
            }
            pictures[terrain] = picture;
            return picture;
        }
    }
}
