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
        public bool floorOwned;
        public bool floorOthers = true;
        public float floorAmount = FloorRule.SeamsMostly;
        private const bool FloorOwnedBefore = true;
        private const float FloorAmountBefore = 1f;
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
        public float effectStart;
        public bool keepIvy;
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

        internal int generation = NoticeRule.Generation;
        internal int noticeSeen;
        internal bool read;

        private static void Keep<T>(ref T value, string label, T start)
        {
            Scribe_Values.Look(ref value, label, start, true);
        }

        internal void AsBefore()
        {
            floorOwned = FloorOwnedBefore;
            floorAmount = FloorAmountBefore;
        }

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.LoadingVars) read = true;
            Keep(ref generation, "generation", 0);
            Keep(ref noticeSeen, "noticeSeen", 0);
            bool before = Scribe.mode == LoadSaveMode.LoadingVars && generation < 1;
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
            Keep(ref enabled, "enabled", true);
            Keep(ref moss, "moss", true);
            Keep(ref stain, "stain", true);
            Keep(ref rust, "rust", true);
            Keep(ref soot, "soot", true);
            Keep(ref dust, "dust", true);
            Keep(ref mossStrength, "mossStrength", 1f);
            Keep(ref stainStrength, "stainStrength", 1f);
            Keep(ref rustStrength, "rustStrength", 1f);
            Keep(ref sootStrength, "sootStrength", 1f);
            Keep(ref dustStrength, "dustStrength", 1f);
            Keep(ref dustStyle, "dustStyle", 0);
            Keep(ref markStyle, "markStyle", 1);
            Keep(ref softMarks, "softMarks", true);
            Keep(ref ivy, "ivy", true);
            Keep(ref mossStyle, "mossStyle", 1);
            Keep(ref floorSeams, "floorSeams", true);
            Keep(ref floorOwned, "floorOwned", before && FloorOwnedBefore);
            Keep(ref floorOthers, "floorOthers", true);
            Keep(ref floorAmount, "floorAmount", before ? FloorAmountBefore : FloorRule.SeamsMostly);
            Keep(ref wallBands, "wallBands", true);
            Keep(ref ivyStrength, "ivyStrength", IvyStrengthDefault);
            Keep(ref daysToFull, "daysToFull", DaysToFullDefault);
            Keep(ref updateDays, "updateDays", 15);
            Keep(ref cap, "cap", 1f);
            Keep(ref placeOutdoor, "placeOutdoor", true);
            Keep(ref outdoorSpeed, "outdoorSpeed", 1f);
            Keep(ref indoorSpeed, "indoorSpeed", 1f);
            Keep(ref placeIndoor, "placeIndoor", true);
            Keep(ref placeSpace, "placeSpace", true);
            Keep(ref placeUnderground, "placeUnderground", true);
            Keep(ref playerOwned, "playerOwned", true);
            Keep(ref freshStart, "freshStart", false);
            Keep(ref looseChunks, "looseChunks", false);
            Keep(ref looseBones, "looseBones", false);
            Keep(ref useUpkeep, "useUpkeep", false);
            Keep(ref restoreOrder, "restoreOrder", true);
            Keep(ref hideFarZoom, "hideFarZoom", HideFarDefault);
            Keep(ref preload, "preload", true);
            Keep(ref cacheAuto, "cacheAuto", true);
            Keep(ref cacheMb, "cacheMb", CacheCapRule.DefaultMb);
            Keep(ref restoreGizmo, "restoreGizmo", true);
            Keep(ref autoRestore, "autoRestore", AutoRestoreDefault);
            Keep(ref autoThreshold, "autoThreshold", AutoRule.Default);
            Keep(ref autoMarks, "autoMarks", true);
            Keep(ref effectBench, "effectBench", false);
            Keep(ref effectDoor, "effectDoor", false);
            Keep(ref effectBeauty, "effectBeauty", false);
            Keep(ref effectClean, "effectClean", false);
            Keep(ref effectBenchStrength, "effectBenchStrength", 1f);
            Keep(ref effectDoorStrength, "effectDoorStrength", 1f);
            Keep(ref effectBeautyStrength, "effectBeautyStrength", 1f);
            Keep(ref effectIvyBeauty, "effectIvyBeauty", true);
            Keep(ref effectStart, "effectStart", 0f);
            Keep(ref keepIvy, "keepIvy", false);
            Keep(ref effectCleanStrength, "effectCleanStrength", 1f);
            Keep(ref rimTalkContext, "rimTalkContext", true);
            Keep(ref settlementDaysMin, "settlementDaysMin", 30f);
            Keep(ref settlementDaysMax, "settlementDaysMax", 120f);
            if (materialMoss == null || materialMoss.Length != MaterialRule.Kinds) materialMoss = (float[])MaterialRule.DefaultMoss.Clone();
            if (materialGrime == null || materialGrime.Length != MaterialRule.Kinds) materialGrime = (float[])MaterialRule.DefaultGrime.Clone();
            if (materialDust == null || materialDust.Length != MaterialRule.Kinds) materialDust = (float[])MaterialRule.DefaultDust.Clone();
            for (int kind = 1; kind < MaterialRule.Kinds; kind++)
            {
                Keep(ref materialMoss[kind], "material" + KindNames[kind] + "Moss", MaterialRule.DefaultMoss[kind]);
                Keep(ref materialGrime[kind], "material" + KindNames[kind] + "Stain", MaterialRule.DefaultGrime[kind]);
                Keep(ref materialDust[kind], "material" + KindNames[kind] + "Dust", MaterialRule.DefaultDust[kind]);
            }
            Keep(ref materialRust, "materialRustingMetalRust", MaterialRule.DefaultRust);
            if (markDensity == null || markDensity.Length != MarkNames.Length) markDensity = (float[])DefaultDensity.Clone();
            if (markVivid == null || markVivid.Length != MarkNames.Length) markVivid = new[] { 1f, 1f, 1f, 1f, 1f, 1f };
            for (int mark = 0; mark < MarkNames.Length; mark++)
            {
                Keep(ref markDensity[mark], MarkNames[mark] + "Density", DefaultDensity[mark]);
                Keep(ref markVivid[mark], MarkNames[mark] + "Vivid", 1f);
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
            floorAmount = fresh.floorAmount;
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
            effectStart = fresh.effectStart;
            keepIvy = fresh.keepIvy;
            effectCleanStrength = fresh.effectCleanStrength;
            rimTalkContext = fresh.rimTalkContext;
            settlementDaysMin = fresh.settlementDaysMin;
            settlementDaysMax = fresh.settlementDaysMax;
            markDensity = (float[])DefaultDensity.Clone();
            markVivid = new[] { 1f, 1f, 1f, 1f, 1f, 1f };
            ResetMaterials();
        }

        internal int Preset
        {
            get
            {
                return PresetRule.Match(new PresetValues
                {
                    cap = cap, ivy = ivy, ivyStrength = ivyStrength, floorOwned = floorOwned, floorOthers = floorOthers,
                    floorAmount = floorAmount, hideFarZoom = hideFarZoom,
                });
            }
            set
            {
                if (value < 0 || value >= PresetRule.Count) return;
                PresetValues to = PresetRule.Of(value);
                cap = to.cap;
                ivy = to.ivy;
                ivyStrength = to.ivyStrength;
                floorOwned = to.floorOwned;
                floorOthers = to.floorOthers;
                floorAmount = to.floorAmount;
                hideFarZoom = to.hideFarZoom;
            }
        }

        internal const int FloorsFull = 0, FloorsSeams = 1, FloorsOff = 2;

        internal int Floors
        {
            get { return !floorOwned ? FloorsOff : floorAmount < 0.75f ? FloorsSeams : FloorsFull; }
            set
            {
                floorOwned = value != FloorsOff;
                if (value == FloorsFull) floorAmount = 1f;
                else if (value == FloorsSeams) floorAmount = FloorRule.SeamsMostly;
            }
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
                keepIvy = keepIvy,
                mossStyle = mossStyle >= 0 && mossStyle < Tuning.MossStyles ? mossStyle : 1,
                floorSeams = floorSeams,
                floorOwned = floorOwned,
                floorOthers = floorOthers,
                floorAmount = Mathf.Clamp(floorAmount, FloorRule.LeastPart, 1f),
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
                + "|" + string.Join(",", materialMoss) + "|" + string.Join(",", materialGrime) + "|" + string.Join(",", materialDust) + "|" + materialRust + "|" + dustStyle + "|" + ivy + "|" + ivyStrength + "|" + mossStyle + "|" + floorSeams + "|" + wallBands + "|" + markStyle + "|" + softMarks + "|" + outdoorSpeed + "|" + indoorSpeed + "|" + floorOwned + floorOthers + "|" + floorAmount + "|" + keepIvy;
        }
    }
}
