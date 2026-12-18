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
        internal const int FloorQueue = 2399;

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
            material.SetColor("_WeatheringMoss", Look(MossColour));
            material.SetColor("_WeatheringGrime", Look(t.stampGrimeColor));
            material.SetColor("_WeatheringRust", Look(t.stampRustColor));
            material.SetColor("_WeatheringSoot", Look(t.stampSootColor));
            material.SetColor("_WeatheringDust", Look(t.stampDustColor));
            material.SetColor("_WeatheringIvy", Look(IvyColour));
            material.SetVector("_WeatheringStyle", new Vector4(t.mossStyle, t.markStyle, t.softStyle, t.dustStyle));
            if (IvyLeaves.Ready)
            {
                material.SetTexture("_IvyLeaves0", IvyLeaves.Map(0));
                material.SetTexture("_IvyLeaves1", IvyLeaves.Map(1));
                material.SetTexture("_IvyLeaves2", IvyLeaves.Map(2));
            }
            material.SetVector("_WeatheringLeaves", new Vector4(IvyLeaves.Ready ? 1f : 0f, 0f, 0f, 0f));
            material.SetVector("_WeatheringCheck", Check);
        }

        internal static Vector4 Check;

        internal static Color32 ColorOf(Amounts amounts)
        {
            return new Color32(Growth(amounts), amounts.grime, amounts.rust, amounts.soot);
        }

        internal static byte Growth(Amounts amounts)
        {
            int both = amounts.moss + amounts.dust;
            return (byte)(both > 255 ? 255 : both);
        }

        internal const int IvySteps = 16;

        internal static System.Func<ThingDef, bool> RimOnly;
        internal const float RimShift = 2f * (IvySteps + 1) * 11;

        internal static bool IsRimOnly(ThingDef def)
        {
            System.Func<ThingDef, bool> ask = RimOnly;
            return ask != null && def != null && ask(def);
        }

        internal static float LookShift(ThingDef def)
        {
            return IsRimOnly(def) ? RimShift : 0f;
        }

        internal static float DustShift(Amounts amounts)
        {
            return 2f * (IvyStep(amounts.ivy) + (IvySteps + 1) * DustStep(amounts));
        }

        internal static float DustShift(Amounts one, Amounts other)
        {
            return 2f * (IvyStep(one.ivy <= other.ivy ? one.ivy : other.ivy) + (IvySteps + 1) * DustStep(one.dust >= other.dust ? one : other));
        }

        private static int DustStep(Amounts amounts)
        {
            int both = amounts.moss + amounts.dust;
            if (both <= 0 || amounts.dust == 0) return 0;
            return Mathf.RoundToInt(10f * amounts.dust / both);
        }

        private static int IvyStep(byte ivy)
        {
            return ivy < Channel.MinVisible ? 0 : (ivy * IvySteps + 254) / 255;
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

        internal static bool TryStyle(out Vector4 style)
        {
            style = default(Vector4);
            if (outlineMaterials.Count == 0 || outlineMaterials[0] == null) return false;
            style = outlineMaterials[0].GetVector("_WeatheringStyle");
            return true;
        }

        internal static void Forget(Material material)
        {
            outlineMaterials.Remove(material);
        }

        private static int coloured = -1;
        private static float climateWet = -1f, climateWarm = -1f, climateDry = -1f, climateChill = 0f;
        private static float[] ivyColour, mossColour;

        internal static float[] MossColour
        {
            get { return mossColour ?? Tuning.Current.stampMossColor; }
        }

        internal static float[] IvyColour
        {
            get { return ivyColour ?? Tuning.Current.stampIvyColor; }
        }

        internal static void Fresh(float wetness, float warmth, float dryness, float chill)
        {
            bool moved = Mathf.Abs(wetness - climateWet) > 0.004f || Mathf.Abs(warmth - climateWarm) > 0.004f || Mathf.Abs(dryness - climateDry) > 0.004f
                || Mathf.Abs(chill - climateChill) > 0.004f;
            if (coloured == Tuning.Version && !moved) return;
            coloured = Tuning.Version;
            climateWet = wetness;
            climateWarm = warmth;
            climateDry = dryness;
            climateChill = chill;
            ApplyAll();
        }

        internal static void ApplyAll()
        {
            if (climateWet >= 0f)
            {
                ivyColour = ColourRule.Cold(ColourRule.Climate(Tuning.Current.stampIvyColor, climateWet, climateWarm, climateDry), climateChill);
                mossColour = ColourRule.Cold(Tuning.Current.stampMossColor, climateChill);
            }
            for (int i = 0; i < outlineMaterials.Count; i++) ApplyOutline(outlineMaterials[i]);
        }

        private static Color Look(float[] rgba)
        {
            return new Color(rgba[0], rgba[1], rgba[2], Mathf.Clamp01(rgba[3]));
        }
    }
}
