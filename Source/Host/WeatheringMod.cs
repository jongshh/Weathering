using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using Weathering.Upkeep;
using Weathering.Compat;
using Weathering.Core;
using Weathering.Effects;
using Weathering.Model;
using Weathering.Render;
using Weathering.Sources;

namespace Weathering.Host
{
    internal sealed class WeatheringMod : Mod
    {
        private readonly WeatheringSettings settings;

        public WeatheringMod(ModContentPack content) : base(content)
        {
            try
            {
                MapCache.Folder = Path.Combine(GenFilePaths.ConfigFolderPath, "Weathering", "Cache");
            }
            catch (Exception e)
            {
                MapCache.Folder = null;
                Log.Warning("[Weathering] No cache folder, maps are kept in memory only: " + e);
            }

            try
            {
                settings = GetSettings<WeatheringSettings>();
            }
            catch (Exception e)
            {
                Log.Warning("[Weathering] The settings could not be read, defaults are used: " + e);
            }
            if (settings == null) settings = new WeatheringSettings();
            Tuning.Set(settings.ToTuning());
            ApiBridge.Bind();
            ApiBridge.LeaveOut(settings.excluded, false);
            MapFacts.RestoredTick = MapComponent_WeatheringUpkeep.RestoredTick;
            MapFacts.ShipOrigin = MapComponent_WeatheringUpkeep.ShipOrigin;
            MapFacts.ShipLanded = MapComponent_WeatheringUpkeep.ShipLanded;
            MapFacts.BridgeLaidTick = MapComponent_WeatheringUpkeep.BridgeLaidTick;
            MapFacts.GeneratedUpTo = MapComponent_WeatheringUpkeep.GeneratedUpTo;
            Push();
            EffectTuning.bench = settings.effectBench;
            EffectTuning.door = settings.effectDoor;
            EffectTuning.beauty = settings.effectBeauty;
            EffectTuning.clean = settings.effectClean;
            MapComponent_WeatheringUpkeep.Restored = AmountTable.Forget;
            MapComponent_WeatheringUpkeep.EachFrame = EffectsSwitch.Frame;
            AutoRestore.AmountOf = ShownAmounts;

            Log.Message("[Weathering] " + VersionText() + " loaded.");
            LongEventHandler.ExecuteWhenFinished(Warm);
        }

        private static Amounts ShownAmounts(Building building)
        {
            Place place;
            return Weatherable.MostOpenPlace(building, out place) ? AmountTable.At(building, place) : default(Amounts);
        }

        internal static double WarmMs;
        internal static int WarmMethods;

        private static void Warm()
        {
            try
            {
                var defs = DefDatabase<ThingDef>.AllDefsListForReading;
                for (int i = 0; i < defs.Count; i++)
                {
                    ThingDef def = defs[i];
                    if (def.category != ThingCategory.Building) continue;
                    Weatherable.KindOf(def);
                    SootFacts.HearthHeat(def);
                    PrintFacts.PrintsItself(def.thingClass);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Looking through the building defs at startup failed. They are looked at on first use instead: " + e, 0x57580005);
            }
            EffectsSwitch.Attach();
            RimTalkBridge.Register();
            MapCache.Prepare();
            long began = Meter.Now();
            try
            {
                const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                foreach (Type type in typeof(WeatheringMod).Assembly.GetTypes())
                {
                    if (type.IsInterface || type.ContainsGenericParameters) continue;
                    foreach (ConstructorInfo made in type.GetConstructors(all))
                    {
                        try
                        {
                            RuntimeHelpers.PrepareMethod(made.MethodHandle);
                            WarmMethods++;
                        }
                        catch (Exception)
                        {
                        }
                    }
                    foreach (MethodInfo method in type.GetMethods(all))
                    {
                        if (method.IsAbstract || method.ContainsGenericParameters) continue;
                        try
                        {
                            RuntimeHelpers.PrepareMethod(method.MethodHandle);
                            WarmMethods++;
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warning("[Weathering] Compiling the mod's methods ahead of time failed. They are compiled on first use: " + e);
            }
            WarmMs = Meter.Ms(Meter.Now() - began);
        }

        public override string SettingsCategory()
        {
            return "WX_SettingsTitle".Translate();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            string before = settings.Signature();
            SettingsWindow.Draw(inRect, settings);
            if (settings.Signature() != before) Tuning.Set(settings.ToTuning());
            Push();
        }

        private void Push()
        {
            UpkeepSwitch.Enabled = settings.restoreOrder;
            RestoreGizmo.Wanted = settings.restoreGizmo;
            AutoRestore.Mode = settings.autoRestore == AutoRestore.Home || settings.autoRestore == AutoRestore.Zone ? settings.autoRestore : AutoRestore.Off;
            AutoRestore.Threshold = Mathf.Clamp(settings.autoThreshold, AutoRule.Least, AutoRule.Most);
            MapDrawLayer_WeatheringDriver.HideThingsBeyond = settings.HideThingsBeyond;
            EffectTuning.benchStrength = settings.effectBenchStrength;
            EffectTuning.doorStrength = settings.effectDoorStrength;
            EffectTuning.beautyStrength = settings.effectBeautyStrength;
            EffectTuning.cleanStrength = settings.effectCleanStrength;
            RimTalkBridge.Wanted = settings.rimTalkContext;
        }

        internal static string VersionText()
        {
            var attribute = typeof(WeatheringMod).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return attribute != null ? attribute.InformationalVersion : "unknown";
        }
    }
}
