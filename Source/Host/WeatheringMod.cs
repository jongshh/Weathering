using System;
using System.Collections.Generic;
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
        private readonly bool writes;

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
            try
            {
                writes = Notices.Begin(this, settings, content);
            }
            catch (Exception e)
            {
                Log.Warning("[Weathering] Looking for the settings of before failed. They are taken as they were read: " + e);
            }
            Tuning.Set(settings.ToTuning());
            ApiBridge.Bind();
            ApiBridge.LeaveOut(settings.excluded, settings.included, false);
            ApiBridge.LeaveOutFloors(settings.excludedFloors, settings.includedFloors, false);
            ApiBridge.KeepToOutline(settings.outlineOnly, false);
            MapFacts.RestoredTick = MapComponent_WeatheringUpkeep.RestoredTick;
            MapFacts.IvyRestoredTick = MapComponent_WeatheringUpkeep.IvyRestoredTick;
            MapFacts.ShipOrigin = MapComponent_WeatheringUpkeep.ShipOrigin;
            MapFacts.ShipLanded = MapComponent_WeatheringUpkeep.ShipLanded;
            MapFacts.BridgeLaidTick = MapComponent_WeatheringUpkeep.BridgeLaidTick;
            MapFacts.FloorLaidTick = MapComponent_WeatheringUpkeep.FloorLaidTick;
            MapFacts.PastAt = MapComponent_WeatheringUpkeep.PastAt;
            MapFacts.OwnedAtStart = GameComponent_WeatheringUpkeep.OwnedAtStart;
            MapFacts.StartDegree = ScenPart_StartWeathering.OfGame;
            MapFacts.GeneratedUpTo = MapComponent_WeatheringUpkeep.GeneratedUpTo;
            LooseFacts.PlacedTick = MapComponent_WeatheringUpkeep.ChunkPlaced;
            LooseFacts.StrippedTick = MapComponent_WeatheringUpkeep.StrippedTick;
            LooseFacts.NoteStripped = MapComponent_WeatheringUpkeep.NoteStripped;
            Push();
            EffectTuning.bench = settings.effectBench;
            EffectTuning.door = settings.effectDoor;
            EffectTuning.beauty = settings.effectBeauty;
            EffectTuning.clean = settings.effectClean;
            MapComponent_WeatheringUpkeep.Restored = building =>
            {
                AmountTable.Forget(building);
                EffectsSwitch.Restored(building);
            };
            MapComponent_WeatheringUpkeep.ResetDone = map =>
            {
                AmountTable.Clear();
                EffectsSwitch.Recount(map);
            };
            MapComponent_WeatheringUpkeep.EachFrame = map =>
            {
                if (!floorsSeen && Tuning.Current.enabled && Tuning.Current.floorSeams) PrepareFloors();
                EffectsSwitch.Frame(map);
                Notices.Frame();
            };
            Log.Message("[Weathering] " + VersionText() + " loaded.");
            LongEventHandler.ExecuteWhenFinished(Warm);
            if (writes) LongEventHandler.ExecuteWhenFinished(WriteOnce);
        }

        private void WriteOnce()
        {
            try
            {
                WriteSettings();
            }
            catch (Exception e)
            {
                Log.Warning("[Weathering] The settings could not be written. They are kept until the game is closed: " + e);
            }
        }

        internal static double WarmMs;
        internal static int WarmMethods;

        private static bool floorsSeen;

        internal static void ClearCache(bool everything = false)
        {
            MapCache.Clear(true, everything);
            PrepareFloors();
        }

        private static void PrepareFloors()
        {
            try
            {
                if (Tuning.Current.enabled && Tuning.Current.ivy) IvyLeaves.Prepare();
                if (Tuning.Current.enabled && Tuning.Current.wallBands) WallBands.Prepare();
                if (!Tuning.Current.enabled || !Tuning.Current.floorSeams) return;
                FloorPlain.Prepare();
                var pictures = FloorFacts.AllPictures();
                if (pictures.Count == 0) return;
                floorsSeen = true;
                MapCache.PrepareSeams(pictures);
            }
            catch (Exception e)
            {
                Log.Error("[Weathering] Making sure of the maps of the floors failed. Floors keep the marks they had: " + e);
            }
        }

        private static void PrepareOrders()
        {
            try
            {
                AutoLook.Prepare();
            }
            catch (Exception e)
            {
                Log.Error("[Weathering] Giving the automatic orders a material of their own failed. They are drawn as orders placed by hand, whatever the setting: " + e);
            }
        }

        private static void Warm()
        {
            LongEventHandler.ExecuteWhenFinished(PrepareFloors);
            LongEventHandler.ExecuteWhenFinished(PrepareOrders);
            try
            {
                var defs = DefDatabase<ThingDef>.AllDefsListForReading;
                for (int i = 0; i < defs.Count; i++)
                {
                    ThingDef def = defs[i];
                    if (def.category == ThingCategory.Item) LooseFacts.ChunkOf(def);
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
                var collections = new HashSet<Type>();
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
                    foreach (FieldInfo field in type.GetFields(all)) WarmCollection(field.FieldType, typeof(WeatheringMod).Assembly, collections);
                }
            }
            catch (Exception e)
            {
                Log.Warning("[Weathering] Compiling the mod's methods ahead of time failed. They are compiled on first use: " + e);
            }
            WarmMs = Meter.Ms(Meter.Now() - began);
        }

        internal static int WarmCollections;

        private static void WarmCollection(Type made, Assembly mine, HashSet<Type> seen)
        {
            if (made.IsArray || made.IsByRef || made.IsPointer)
            {
                Type inner = made.GetElementType();
                if (inner != null) WarmCollection(inner, mine, seen);
                return;
            }
            if (!made.IsConstructedGenericType || made.ContainsGenericParameters) return;
            Type[] arguments = made.GetGenericArguments();
            for (int i = 0; i < arguments.Length; i++) WarmCollection(arguments[i], mine, seen);
            if (made.Assembly == mine || !HoldsOwnValue(made, mine) || !seen.Add(made)) return;
            var handles = new RuntimeTypeHandle[arguments.Length];
            for (int i = 0; i < arguments.Length; i++) handles[i] = arguments[i].TypeHandle;
            WarmCollections++;
            WarmMembers(made, handles);
            WarmInner(made.GetGenericTypeDefinition(), arguments, handles);
        }

        private static void WarmInner(Type definition, Type[] arguments, RuntimeTypeHandle[] handles)
        {
            foreach (Type inner in definition.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (inner.GetGenericArguments().Length != arguments.Length) continue;
                try
                {
                    WarmMembers(inner.MakeGenericType(arguments), handles);
                    WarmInner(inner, arguments, handles);
                }
                catch (Exception)
                {
                }
            }
        }

        private static void WarmMembers(Type made, RuntimeTypeHandle[] handles)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (ConstructorInfo method in made.GetConstructors(all)) WarmOne(method, handles);
            foreach (MethodInfo method in made.GetMethods(all)) WarmOne(method, handles);
        }

        private static void WarmOne(MethodBase method, RuntimeTypeHandle[] handles)
        {
            if (method.IsAbstract || method.IsGenericMethodDefinition) return;
            try
            {
                RuntimeHelpers.PrepareMethod(method.MethodHandle, handles);
                WarmMethods++;
            }
            catch (Exception)
            {
            }
        }

        private static bool HoldsOwnValue(Type made, Assembly mine)
        {
            Type[] arguments = made.GetGenericArguments();
            for (int i = 0; i < arguments.Length; i++)
            {
                Type argument = arguments[i];
                if (!argument.IsValueType) continue;
                if (argument.Assembly == mine) return true;
                if (argument.IsConstructedGenericType && HoldsOwnValue(argument, mine)) return true;
            }
            return false;
        }

        public override string SettingsCategory()
        {
            return "WX_SettingsTitle".Translate();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            string before = settings.Signature();
            SettingsWindow.Draw(inRect, settings);
            Apply(before);
        }

        internal void Apply(string before)
        {
            if (settings.Signature() != before)
            {
                bool seams = Tuning.Current.enabled && Tuning.Current.floorSeams;
                bool bands = Tuning.Current.enabled && Tuning.Current.wallBands;
                bool leaves = Tuning.Current.enabled && Tuning.Current.ivy;
                int marks = Tuning.Current.markStyle;
                Tuning.Set(settings.ToTuning());
                if (Tuning.Current.markStyle != marks) MapCache.Clear(false);
                if (!bands && Tuning.Current.enabled && Tuning.Current.wallBands) WallBands.Prepare();
                if (!leaves && Tuning.Current.enabled && Tuning.Current.ivy) IvyLeaves.Prepare();
                if (!seams) PrepareFloors();
            }
            Push();
        }

        internal void Push()
        {
            UpkeepSwitch.Enabled = settings.restoreOrder;
            RestoreGizmo.Wanted = settings.restoreGizmo;
            AutoRestore.Mode = settings.autoRestore == AutoRestore.Home || settings.autoRestore == AutoRestore.Zone ? settings.autoRestore : AutoRestore.Off;
            AutoRestore.Threshold = Mathf.Clamp(settings.autoThreshold, AutoRule.Least, AutoRule.Most);
            AutoLook.Shown = settings.autoMarks;
            BenchUse.Enabled = settings.useUpkeep;
            MapDrawLayer_WeatheringDriver.HideThingsBeyond = settings.HideThingsBeyond;
            MapPreparation.Wanted = settings.preload;
            MapCache.CapMb = settings.CacheCapMb();
            EffectTuning.benchStrength = settings.effectBenchStrength;
            EffectTuning.doorStrength = settings.effectDoorStrength;
            EffectTuning.beautyStrength = settings.effectBeautyStrength;
            EffectTuning.ivyBeauty = settings.effectIvyBeauty;
            EffectTuning.cleanStrength = settings.effectCleanStrength;
            EffectTuning.start = Mathf.Clamp(settings.effectStart, 0f, EffectRule.MostStart);
            RimTalkBridge.Wanted = settings.rimTalkContext;
        }

        internal static string VersionText()
        {
            var attribute = typeof(WeatheringMod).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return attribute != null ? attribute.InformationalVersion : "unknown";
        }
    }
}
