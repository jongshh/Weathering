using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Render
{
    internal static class OverlayMaterials
    {
        internal const string FlagDefName = "Weathering_Dirty";
        internal const string OutlineShaderDefName = "Weathering_Outline";

        internal const float YOffset = Altitudes.AltInc / 120f;

        internal const int RealtimeQueue = 2905;
        internal const int PageQueue = 2901;

        private static ulong ownFlag;
        private static bool flagResolved;
        private static Shader outlineShader;
        private static bool outlineResolved;
        private static readonly List<Material> outlineMaterials = new List<Material>();

        internal static Shader OutlineShader
        {
            get
            {
                if (!outlineResolved)
                {
                    outlineResolved = true;
                    ShaderDef def = DefDatabase<ShaderDef>.GetNamedSilentFail(OutlineShaderDefName);
                    outlineShader = def != null ? def.Shader : null;
                    if (outlineShader == null) Log.Error("[Weathering] ShaderDef " + OutlineShaderDefName + " did not load. Things other than walls get no weathering.");
                }
                return outlineShader;
            }
        }

        internal static Material CreateOutline(Texture map, string name, int queue = 0)
        {
            Shader s = OutlineShader;
            if (s == null) return null;
            var material = new Material(s);
            material.name = "WeatheringOutline_" + name;
            material.mainTexture = map;
            if (queue > 0) material.renderQueue = queue;
            ApplyOutline(material);
            outlineMaterials.Add(material);
            return material;
        }

        private static void ApplyOutline(Material material)
        {
            Tuning t = Tuning.Current;
            material.SetColor("_WeatheringMoss", Look(t.stampMossColor));
            material.SetColor("_WeatheringGrime", Look(t.stampGrimeColor));
            material.SetColor("_WeatheringRust", Look(t.stampRustColor));
            material.SetColor("_WeatheringSoot", Look(t.stampSootColor));
            material.SetColor("_WeatheringDust", Look(t.stampDustColor));
        }

        internal static Color32 ColorOf(Amounts amounts)
        {
            return new Color32(Growth(amounts), amounts.grime, amounts.rust, amounts.soot);
        }

        internal static byte Growth(Amounts amounts)
        {
            int both = amounts.moss + amounts.dust;
            return (byte)(both > 255 ? 255 : both);
        }

        internal static float DustShift(Amounts amounts)
        {
            int both = amounts.moss + amounts.dust;
            if (both <= 0 || amounts.dust == 0) return 0f;
            return 2f * Mathf.Round(10f * amounts.dust / both);
        }

        internal static ulong OwnFlag
        {
            get
            {
                if (!flagResolved)
                {
                    flagResolved = true;
                    MapMeshFlagDef def = DefDatabase<MapMeshFlagDef>.GetNamedSilentFail(FlagDefName);
                    ownFlag = def != null ? (ulong)def : 0UL;
                }
                return ownFlag;
            }
        }

        internal static ulong SectionMask
        {
            get
            {
                return (ulong)MapMeshFlagDefOf.Buildings | (ulong)MapMeshFlagDefOf.FogOfWar | (ulong)MapMeshFlagDefOf.Roofs
                    | (ulong)MapMeshFlagDefOf.BuildingsDamage | (ulong)MapMeshFlagDefOf.Terrain | OwnFlag;
            }
        }

        internal static int Count { get { return outlineMaterials.Count; } }

        internal static bool TryColour(string property, out Color colour)
        {
            colour = default(Color);
            if (outlineMaterials.Count == 0 || outlineMaterials[0] == null) return false;
            colour = outlineMaterials[0].GetColor(property);
            return true;
        }

        internal static void Forget(Material material)
        {
            outlineMaterials.Remove(material);
        }

        private static int coloured = -1;

        internal static void Fresh()
        {
            if (coloured == Tuning.Version) return;
            coloured = Tuning.Version;
            ApplyAll();
        }

        internal static void ApplyAll()
        {
            for (int i = 0; i < outlineMaterials.Count; i++) ApplyOutline(outlineMaterials[i]);
        }

        private static Color Look(float[] rgba)
        {
            return new Color(rgba[0], rgba[1], rgba[2], Mathf.Clamp01(rgba[3]));
        }
    }
}
