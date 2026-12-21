using System.Collections.Generic;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Upkeep;

namespace Weathering.Host
{
    internal sealed class WeatheringSettings : ModSettings
    {
        public bool enabled = true;
        public bool moss = true;
        public bool stain = true;
        public bool rust = true;
        public bool soot = true;
        public bool dust = true;
        public float mossStrength = 1f;
        public float stainStrength = 1f;
        public float rustStrength = 1f;
        public float sootStrength = 1f;
        public float dustStrength = 1f;
        public int dustStyle;
        public int markStyle = 1;
        public bool softMarks = true;
        public int mossStyle = 1;
        public bool floorSeams = true;
        public bool floorOwned = true;
        public bool floorOthers = true;
        public bool wallBands = true;
        public bool ivy = true;
        public float ivyStrength = IvyStrengthDefault;
        internal const float IvyStrengthDefault = 1.5f;
        public float daysToFull = DaysToFullDefault;
        public int updateDays = 15;
        public float cap = 1f;
        public bool placeOutdoor = true, placeIndoor = true, placeSpace = true, placeUnderground = true;
        public float outdoorSpeed = 1f, indoorSpeed = 1f;
        public bool playerOwned = true;
        public bool freshStart;
        public bool looseChunks;
        public bool looseBones;
        public bool useUpkeep;
        public bool restoreOrder = true;
        public float hideFarZoom = HideFarDefault;
        public bool preload = true;
        public bool cacheAuto = true;
        public int cacheMb = CacheCapRule.DefaultMb;
        internal const float HideFarDefault = 36f, HideFarLeast = 12f, HideFarNever = 123f;
        internal const float DaysToFullDefault = 360f;
        internal static readonly float[] DefaultDensity = { 1f, 0.4f, 1f, 0.4f, 1f, 1f };

        internal float HideThingsBeyond { get { return hideFarZoom >= HideFarNever ? 0f : Mathf.Max(HideFarLeast, hideFarZoom); } }
        public bool restoreGizmo = true;
        internal const int AutoRestoreDefault = AutoRestore.Zone;
        public int autoRestore = AutoRestoreDefault;
        public float autoThreshold = AutoRule.Default;
        public bool autoMarks = true;
        public bool effectBench, effectDoor, effectBeauty, effectClean;
        public float effectBenchStrength = 1f, effectDoorStrength = 1f, effectBeautyStrength = 1f, effectCleanStrength = 1f;
        public bool effectIvyBeauty = true;
        public bool rimTalkContext = true;
        public float settlementDaysMin = 30f;
        public float settlementDaysMax = 120f;
        public float[] markDensity = (float[])DefaultDensity.Clone();
        public float[] markVivid = { 1f, 1f, 1f, 1f, 1f, 1f };
        internal static readonly string[] MarkNames = { "moss", "stain", "rust", "soot", "dust", "ivy" };

        public float[] materialMoss = (float[])MaterialRule.DefaultMoss.Clone();
        public float[] materialGrime = (float[])MaterialRule.DefaultGrime.Clone();
        public float[] materialDust = (float[])MaterialRule.DefaultDust.Clone();
        public float materialRust = MaterialRule.DefaultRust;

        internal static readonly string[] KindNames = { "Other", "Wood", "Stone", "RustingMetal", "Metal", "Fabric", "Leather" };

        public List<string> excluded = new List<string>();
        public List<string> included = new List<string>();
        public List<string> outlineOnly = new List<string>();
        public List<string> excludedFloors = new List<string>();
        public List<string> includedFloors = new List<string>();

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref excludedFloors, "excludedFloorDefs", LookMode.Value);
            if (excludedFloors == null) excludedFloors = new List<string>();
            if (Scribe.mode == LoadSaveMode.LoadingVars) excludedFloors.RemoveAll(name => string.IsNullOrEmpty(name));
            Scribe_Collections.Look(ref includedFloors, "includedFloorDefs", LookMode.Value);
            if (includedFloors == null) includedFloors = new List<string>();
            if (Scribe.mode == LoadSaveMode.LoadingVars) includedFloors.RemoveAll(name => string.IsNullOrEmpty(name));
            Scribe_Collections.Look(ref excluded, "excludedDefs", LookMode.Value);
            if (excluded == null) excluded = new List<string>();
            if (Scribe.mode == LoadSaveMode.LoadingVars) excluded.RemoveAll(name => string.IsNullOrEmpty(name));
            Scribe_Collections.Look(ref included, "includedDefs", LookMode.Value);
            if (included == null) included = new List<string>();
            if (Scribe.mode == LoadSaveMode.LoadingVars) included.RemoveAll(name => string.IsNullOrEmpty(name));
            Scribe_Collections.Look(ref outlineOnly, "outlineOnlyDefs", LookMode.Value);
            if (outlineOnly == null) outlineOnly = new List<string>();
            if (Scribe.mode == LoadSaveMode.LoadingVars) outlineOnly.RemoveAll(name => string.IsNullOrEmpty(name));
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref moss, "moss", true);
            Scribe_Values.Look(ref stain, "stain", true);
            Scribe_Values.Look(ref rust, "rust", true);
            Scribe_Values.Look(ref soot, "soot", true);
            Scribe_Values.Look(ref dust, "dust", true);
            Scribe_Values.Look(ref mossStrength, "mossStrength", 1f);
            Scribe_Values.Look(ref stainStrength, "stainStrength", 1f);
            Scribe_Values.Look(ref rustStrength, "rustStrength", 1f);
            Scribe_Values.Look(ref sootStrength, "sootStrength", 1f);
            Scribe_Values.Look(ref dustStrength, "dustStrength", 1f);
            Scribe_Values.Look(ref dustStyle, "dustStyle", 0);
            Scribe_Values.Look(ref markStyle, "markStyle", 1);
            Scribe_Values.Look(ref softMarks, "softMarks", true);
            Scribe_Values.Look(ref ivy, "ivy", true);
            Scribe_Values.Look(ref mossStyle, "mossStyle", 1);
            Scribe_Values.Look(ref floorSeams, "floorSeams", true);
            Scribe_Values.Look(ref floorOwned, "floorOwned", true);
            Scribe_Values.Look(ref floorOthers, "floorOthers", true);
            Scribe_Values.Look(ref wallBands, "wallBands", true);
            Scribe_Values.Look(ref ivyStrength, "ivyStrength", IvyStrengthDefault);
            Scribe_Values.Look(ref daysToFull, "daysToFull", DaysToFullDefault);
            Scribe_Values.Look(ref updateDays, "updateDays", 15);
            Scribe_Values.Look(ref cap, "cap", 1f);
            Scribe_Values.Look(ref placeOutdoor, "placeOutdoor", true);
            Scribe_Values.Look(ref outdoorSpeed, "outdoorSpeed", 1f);
            Scribe_Values.Look(ref indoorSpeed, "indoorSpeed", 1f);
            Scribe_Values.Look(ref placeIndoor, "placeIndoor", true);
            Scribe_Values.Look(ref placeSpace, "placeSpace", true);
            Scribe_Values.Look(ref placeUnderground, "placeUnderground", true);
            Scribe_Values.Look(ref playerOwned, "playerOwned", true);
            Scribe_Values.Look(ref freshStart, "freshStart", false);
            Scribe_Values.Look(ref looseChunks, "looseChunks", false);
            Scribe_Values.Look(ref looseBones, "looseBones", false);
            Scribe_Values.Look(ref useUpkeep, "useUpkeep", false);
            Scribe_Values.Look(ref restoreOrder, "restoreOrder", true);
            Scribe_Values.Look(ref hideFarZoom, "hideFarZoom", HideFarDefault);
            Scribe_Values.Look(ref preload, "preload", true);
            Scribe_Values.Look(ref cacheAuto, "cacheAuto", true);
            Scribe_Values.Look(ref cacheMb, "cacheMb", CacheCapRule.DefaultMb);
            Scribe_Values.Look(ref restoreGizmo, "restoreGizmo", true);
            Scribe_Values.Look(ref autoRestore, "autoRestore", AutoRestoreDefault);
            Scribe_Values.Look(ref autoThreshold, "autoThreshold", AutoRule.Default);
            Scribe_Values.Look(ref autoMarks, "autoMarks", true);
            Scribe_Values.Look(ref effectBench, "effectBench", false);
            Scribe_Values.Look(ref effectDoor, "effectDoor", false);
            Scribe_Values.Look(ref effectBeauty, "effectBeauty", false);
            Scribe_Values.Look(ref effectClean, "effectClean", false);
            Scribe_Values.Look(ref effectBenchStrength, "effectBenchStrength", 1f);
            Scribe_Values.Look(ref effectDoorStrength, "effectDoorStrength", 1f);
            Scribe_Values.Look(ref effectBeautyStrength, "effectBeautyStrength", 1f);
            Scribe_Values.Look(ref effectIvyBeauty, "effectIvyBeauty", true);
            Scribe_Values.Look(ref effectCleanStrength, "effectCleanStrength", 1f);
            Scribe_Values.Look(ref rimTalkContext, "rimTalkContext", true);
            Scribe_Values.Look(ref settlementDaysMin, "settlementDaysMin", 30f);
            Scribe_Values.Look(ref settlementDaysMax, "settlementDaysMax", 120f);
            if (materialMoss == null || materialMoss.Length != MaterialRule.Kinds) materialMoss = (float[])MaterialRule.DefaultMoss.Clone();
            if (materialGrime == null || materialGrime.Length != MaterialRule.Kinds) materialGrime = (float[])MaterialRule.DefaultGrime.Clone();
            if (materialDust == null || materialDust.Length != MaterialRule.Kinds) materialDust = (float[])MaterialRule.DefaultDust.Clone();
            for (int kind = 1; kind < MaterialRule.Kinds; kind++)
            {
                Scribe_Values.Look(ref materialMoss[kind], "material" + KindNames[kind] + "Moss", MaterialRule.DefaultMoss[kind]);
                Scribe_Values.Look(ref materialGrime[kind], "material" + KindNames[kind] + "Stain", MaterialRule.DefaultGrime[kind]);
                Scribe_Values.Look(ref materialDust[kind], "material" + KindNames[kind] + "Dust", MaterialRule.DefaultDust[kind]);
            }
            Scribe_Values.Look(ref materialRust, "materialRustingMetalRust", MaterialRule.DefaultRust);
            if (markDensity == null || markDensity.Length != MarkNames.Length) markDensity = (float[])DefaultDensity.Clone();
            if (markVivid == null || markVivid.Length != MarkNames.Length) markVivid = new[] { 1f, 1f, 1f, 1f, 1f, 1f };
            for (int mark = 0; mark < MarkNames.Length; mark++)
            {
                Scribe_Values.Look(ref markDensity[mark], MarkNames[mark] + "Density", DefaultDensity[mark]);
                Scribe_Values.Look(ref markVivid[mark], MarkNames[mark] + "Vivid", 1f);
            }
        }

        internal void Reset()
        {
            var fresh = new WeatheringSettings();
            enabled = fresh.enabled;
            moss = fresh.moss;
            stain = fresh.stain;
            rust = fresh.rust;
            soot = fresh.soot;
            dust = fresh.dust;
            mossStrength = fresh.mossStrength;
            stainStrength = fresh.stainStrength;
            rustStrength = fresh.rustStrength;
            sootStrength = fresh.sootStrength;
            dustStrength = fresh.dustStrength;
            dustStyle = fresh.dustStyle;
            markStyle = fresh.markStyle;
            softMarks = fresh.softMarks;
            ivy = fresh.ivy;
            mossStyle = fresh.mossStyle;
            floorSeams = fresh.floorSeams;
            floorOwned = fresh.floorOwned;
            floorOthers = fresh.floorOthers;
            wallBands = fresh.wallBands;
            ivyStrength = fresh.ivyStrength;
            daysToFull = fresh.daysToFull;
            updateDays = fresh.updateDays;
            cap = fresh.cap;
            placeOutdoor = fresh.placeOutdoor;
            outdoorSpeed = fresh.outdoorSpeed;
            indoorSpeed = fresh.indoorSpeed;
            placeIndoor = fresh.placeIndoor;
            placeSpace = fresh.placeSpace;
            placeUnderground = fresh.placeUnderground;
            playerOwned = fresh.playerOwned;
            freshStart = fresh.freshStart;
            looseChunks = fresh.looseChunks;
            looseBones = fresh.looseBones;
            useUpkeep = fresh.useUpkeep;
            restoreOrder = fresh.restoreOrder;
            hideFarZoom = fresh.hideFarZoom;
            preload = fresh.preload;
            cacheAuto = fresh.cacheAuto;
            cacheMb = fresh.cacheMb;
            restoreGizmo = fresh.restoreGizmo;
            autoRestore = fresh.autoRestore;
            autoThreshold = fresh.autoThreshold;
            autoMarks = fresh.autoMarks;
            effectBench = fresh.effectBench;
            effectDoor = fresh.effectDoor;
            effectBeauty = fresh.effectBeauty;
            effectClean = fresh.effectClean;
            effectBenchStrength = fresh.effectBenchStrength;
            effectDoorStrength = fresh.effectDoorStrength;
            effectBeautyStrength = fresh.effectBeautyStrength;
            effectIvyBeauty = fresh.effectIvyBeauty;
            effectCleanStrength = fresh.effectCleanStrength;
            rimTalkContext = fresh.rimTalkContext;
            settlementDaysMin = fresh.settlementDaysMin;
            settlementDaysMax = fresh.settlementDaysMax;
            markDensity = (float[])DefaultDensity.Clone();
            markVivid = new[] { 1f, 1f, 1f, 1f, 1f, 1f };
            ResetMaterials();
        }

        internal void ResetMaterials()
        {
            materialMoss = (float[])MaterialRule.DefaultMoss.Clone();
            materialGrime = (float[])MaterialRule.DefaultGrime.Clone();
            materialDust = (float[])MaterialRule.DefaultDust.Clone();
            materialRust = MaterialRule.DefaultRust;
        }

        private static float[] Limited(float[] values, float[] defaults)
        {
            var limited = new float[MaterialRule.Kinds];
            for (int i = 0; i < limited.Length; i++)
                limited[i] = i == 0 ? 1f : Mathf.Clamp(values != null && i < values.Length ? values[i] : defaults[i], 0f, MaterialRule.Most);
            return limited;
        }

        private float[] Colour(float[] plain, int mark)
        {
            return ColourRule.Adjust(plain, markDensity != null && mark < markDensity.Length ? markDensity[mark] : DefaultDensity[mark], markVivid != null && mark < markVivid.Length ? markVivid[mark] : 1f);
        }

        internal int CacheCapMb()
        {
            return cacheAuto ? AutoCacheMb() : CacheCapRule.Clamp(cacheMb);
        }

        private static int cacheCapMb = -1;

        internal static int AutoCacheMb()
        {
            if (cacheCapMb > 0) return cacheCapMb;
            long free = -1;
            try
            {
                string root = System.IO.Path.GetPathRoot(GenFilePaths.ConfigFolderPath);
                if (!string.IsNullOrEmpty(root)) free = new System.IO.DriveInfo(root).AvailableFreeSpace;
            }
            catch (System.Exception e)
            {
                Log.WarningOnce("[Weathering] The free space of the drive could not be read; the map cache keeps to " + CacheCapRule.SmallMb + " MB: " + e, 0x57580115);
            }
            cacheCapMb = CacheCapRule.CapMb(free);
            return cacheCapMb;
        }

        internal Tuning ToTuning()
        {
            var plain = new Tuning();
            return new Tuning
            {
                stampMossColor = Colour(plain.stampMossColor, 0),
                stampGrimeColor = Colour(plain.stampGrimeColor, 1),
                stampRustColor = Colour(plain.stampRustColor, 2),
                stampSootColor = Colour(plain.stampSootColor, 3),
                stampDustColor = Colour(plain.stampDustColor, 4),
                stampIvyColor = Colour(plain.stampIvyColor, 5),
                enabled = enabled,
                moss = moss,
                grime = stain,
                rust = rust,
                soot = soot,
                dust = dust,
                mossStrength = Mathf.Clamp(mossStrength, 0f, 2f),
                grimeStrength = Mathf.Clamp(stainStrength, 0f, 2f),
                rustStrength = Mathf.Clamp(rustStrength, 0f, 2f),
                sootStrength = Mathf.Clamp(sootStrength, 0f, 2f),
                dustStrength = Mathf.Clamp(dustStrength, 0f, 2f),
                dustStyle = dustStyle >= 0 && dustStyle < Tuning.DustStyles ? dustStyle : 0,
                markStyle = markStyle >= 0 && markStyle < Tuning.MarkStyles ? markStyle : 1,
                softStyle = softMarks ? 1 : 0,
                ivy = ivy,
                mossStyle = mossStyle >= 0 && mossStyle < Tuning.MossStyles ? mossStyle : 1,
                floorSeams = floorSeams,
                floorOwned = floorOwned,
                floorOthers = floorOthers,
                wallBands = wallBands,
                ivyStrength = Mathf.Clamp(ivyStrength, 0f, 2f),
                daysToFull = Mathf.Clamp(daysToFull, 30f, 600f),
                updateDays = Mathf.Clamp(updateDays, 1, 120),
                cap = Mathf.Clamp01(cap),
                placeSky = placeOutdoor,
                outdoorSpeed = Mathf.Clamp(outdoorSpeed, 0f, Tuning.SpeedMost),
                indoorSpeed = Mathf.Clamp(indoorSpeed, 0f, Tuning.SpeedMost),
                placeIndoor = placeIndoor,
                placeSpace = placeSpace,
                placeUnderground = placeUnderground,
                playerOwned = playerOwned,
                freshStart = freshStart,
                looseChunks = looseChunks,
                looseBones = looseBones,
                settlementDaysMin = Mathf.Clamp(Mathf.Min(settlementDaysMin, settlementDaysMax), 0f, 240f),
                settlementDaysMax = Mathf.Clamp(Mathf.Max(settlementDaysMin, settlementDaysMax), 0f, 240f),
                materialMoss = Limited(materialMoss, MaterialRule.DefaultMoss),
                materialGrime = Limited(materialGrime, MaterialRule.DefaultGrime),
                materialDust = Limited(materialDust, MaterialRule.DefaultDust),
                materialRust = Mathf.Clamp(materialRust, 0f, MaterialRule.Most),
            };
        }

        internal string Signature()
        {
            return enabled + "|" + moss + "|" + stain + "|" + rust + "|" + soot + "|" + mossStrength + "|" + stainStrength + "|" + rustStrength + "|" + sootStrength + "|" + dust + "|" + dustStrength
                + "|" + daysToFull + "|" + updateDays + "|" + cap + "|" + placeOutdoor + placeIndoor + placeSpace + placeUnderground + playerOwned + looseChunks + looseBones + freshStart + "|" + settlementDaysMin + "|" + settlementDaysMax
                + "|" + string.Join(",", markDensity) + "|" + string.Join(",", markVivid)
                + "|" + string.Join(",", materialMoss) + "|" + string.Join(",", materialGrime) + "|" + string.Join(",", materialDust) + "|" + materialRust + "|" + dustStyle + "|" + ivy + "|" + ivyStrength + "|" + mossStyle + "|" + floorSeams + "|" + wallBands + "|" + markStyle + "|" + softMarks + "|" + outdoorSpeed + "|" + indoorSpeed + "|" + floorOwned + floorOthers;
        }
    }
}
