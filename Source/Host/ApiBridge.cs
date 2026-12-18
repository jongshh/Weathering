using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using Weathering.Api;
using Weathering.Core;
using Weathering.Effects;
using Weathering.Model;
using Weathering.Render;
using Weathering.Sources;

namespace Weathering.Host
{
    internal static class ApiBridge
    {
        private struct Extra
        {
            public Graphic graphic;
            public Vector3 offset;
        }

        private sealed class Word
        {
            public Described.Picture picture = Described.Picture.Auto;
            public bool moves;
            public Vector3 shift;
            public bool rustFromCost = true;
            public List<Extra> extras;
        }

        private static readonly Word nothing = new Word();
        private static readonly Dictionary<ThingDef, Word> words = new Dictionary<ThingDef, Word>();
        private static readonly Dictionary<Type, List<WeatheringApi.DrawingEntry>> drawings = new Dictionary<Type, List<WeatheringApi.DrawingEntry>>();
        private static readonly List<WeatheringPlane> told = new List<WeatheringPlane>();
        private static readonly List<SootSource> sootSources = new List<SootSource>();

        internal static void Bind()
        {
            WeatheringModel.Adjust = Adjust;
            WeatheringModel.StuffRust = RustOfStuff;
            WeatheringModel.StuffKind = KindOfStuff;
            WeatheringModel.StuffScale = ScaleOfStuff;
            WeatheringModel.LeftOut = LooseLeftOut;
            WeatheringModel.RustFromCost = def => WordOf(def).rustFromCost;
            Described.PictureOf = def => WordOf(def).picture;
            Described.OpenShift = Shift;
            Described.HasPlanes = def => WordOf(def).extras != null || DrawingsFor(def.thingClass) != null;
            Described.Registered = type => DrawingsFor(type) != null;
            Described.Planes = Planes;
            WeatheringApi.Active = map => Tuning.Current.enabled && MapDrawLayer_WeatheringDriver.For(map) != null;
            WeatheringApi.Amounts = AmountsFor;
            WeatheringApi.Ivy = IvyFor;
            WeatheringApi.Dirty = Invalidate;
            WeatheringApi.Changed = Forget;
            WeatheringApi.RoomAmounts = AmountsIn;
            WeatheringApi.Surroundings = Describe;
            WeatheringApi.AutoStep = global::Weathering.Upkeep.MapComponent_WeatheringUpkeep.StepFromOutside;
            WeatheringApi.ZoneDraw = global::Weathering.Upkeep.MapComponent_WeatheringUpkeep.DrawZoneFromOutside;
        }

        private const int MostThings = 80;
        private const float NearRadius = 5f;

        private static bool Average(List<Thing> things, out float moss, out float grime, out float rust, out float dust)
        {
            long m = 0, g = 0, r = 0, d = 0;
            int counted = 0;
            for (int i = 0; i < things.Count && counted < MostThings; i++)
            {
                var building = things[i] as Building;
                if (building == null || !building.Spawned || Weatherable.KindOf(building.def) == Weatherable.Kind.None) continue;
                Amounts amounts = AmountTable.For(building);
                m += amounts.moss > amounts.ivy ? amounts.moss : amounts.ivy;
                g += amounts.grime;
                r += amounts.rust;
                d += amounts.dust;
                counted++;
            }
            float all = counted * 255f;
            moss = counted > 0 ? m / all : 0f;
            grime = counted > 0 ? g / all : 0f;
            rust = counted > 0 ? r / all : 0f;
            dust = counted > 0 ? d / all : 0f;
            return counted > 0;
        }

        private static WeatheringAmounts AmountsIn(Room room)
        {
            if (room == null || !Tuning.Current.enabled) return default(WeatheringAmounts);
            try
            {
                float moss, grime, rust, dust;
                if (!Average(room.ContainedAndAdjacentThings, out moss, out grime, out rust, out dust)) return default(WeatheringAmounts);
                return new WeatheringAmounts { moss = moss, grime = grime, rust = rust, dust = dust };
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Reading what a room shows for another mod failed: " + e, 0x57580362);
                return default(WeatheringAmounts);
            }
        }

        private static readonly List<Thing> near = new List<Thing>();

        private static string Describe(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || !Tuning.Current.enabled) return "";
            try
            {
                Map map = pawn.Map;
                Room room = pawn.GetRoom();
                float moss, grime, rust, dust;
                bool any;
                if (room != null && room.ProperRoom && !room.PsychologicallyOutdoors)
                {
                    any = Average(room.ContainedAndAdjacentThings, out moss, out grime, out rust, out dust);
                }
                else
                {
                    near.Clear();
                    foreach (IntVec3 cell in GenRadial.RadialCellsAround(pawn.Position, NearRadius, true))
                    {
                        if (!cell.InBounds(map)) continue;
                        Building edifice = map.edificeGrid[cell];
                        if (edifice != null && !near.Contains(edifice)) near.Add(edifice);
                    }
                    any = Average(near, out moss, out grime, out rust, out dust);
                    near.Clear();
                }
                return any ? RoomWords.Describe(moss, grime, rust, dust) : "";
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Describing a pawn's surroundings for another mod failed: " + e, 0x57580363);
                return "";
            }
        }

        internal static void Forget()
        {
            words.Clear();
            drawings.Clear();
            leftOut.Clear();
            leftKnown = leftNames.Length == 0;
            Weatherable.ForgetKinds();
            DoorFacts.Forget();
            WeatheringModel.ForgetCosts();
            AmountTable.Clear();
            if (Current.ProgramState != ProgramState.Playing || Current.Game == null) return;
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(maps[i]);
                if (driver != null) driver.Realtime.SearchAgain();
            }
        }

        private static Word WordOf(ThingDef def)
        {
            if (def == null) return nothing;
            Word word;
            if (words.TryGetValue(def, out word)) return word;
            word = nothing;
            WeatheringExtension extension = def.GetModExtension<WeatheringExtension>();
            if (extension != null)
            {
                word = new Word
                {
                    picture = extension.picture == WeatheringPicture.Plain ? Described.Picture.Plain
                        : extension.picture == WeatheringPicture.None ? Described.Picture.None : Described.Picture.Auto,
                    moves = extension.openShift != Vector3.zero,
                    shift = extension.openShift,
                    rustFromCost = extension.rustFromCost,
                };
                List<WeatheringExtraPicture> pictures = extension.extraPictures;
                if (pictures != null)
                {
                    for (int i = 0; i < pictures.Count; i++)
                    {
                        WeatheringExtraPicture picture = pictures[i];
                        if (picture == null || string.IsNullOrEmpty(picture.texPath)) continue;
                        try
                        {
                            Graphic graphic = GraphicDatabase.Get<Graphic_Single>(picture.texPath, ShaderDatabase.Cutout, picture.drawSize, Color.white);
                            if (graphic == null || graphic.MatSingle == null || graphic.MatSingle.mainTexture == null) continue;
                            if (word.extras == null) word.extras = new List<Extra>();
                            word.extras.Add(new Extra { graphic = graphic, offset = picture.offset });
                        }
                        catch (Exception e)
                        {
                            Log.ErrorOnce("[Weathering] The extra picture " + picture.texPath + " of " + def.defName + " could not be loaded. It gets no weathering: " + e,
                                unchecked((int)0x57580360 ^ def.shortHash));
                        }
                    }
                }
            }
            words[def] = word;
            return word;
        }

        private static bool Shift(ThingDef def, out Vector3 shift)
        {
            Word word = WordOf(def);
            shift = word.shift;
            return word.moves;
        }

        private static List<WeatheringApi.DrawingEntry> DrawingsFor(Type thingClass)
        {
            if (thingClass == null || WeatheringApi.Drawings.Count == 0) return null;
            List<WeatheringApi.DrawingEntry> found;
            if (drawings.TryGetValue(thingClass, out found)) return found;
            found = null;
            List<WeatheringApi.DrawingEntry> all = WeatheringApi.Drawings;
            for (int i = 0; i < all.Count; i++)
            {
                if (!all[i].thingClass.IsAssignableFrom(thingClass)) continue;
                if (found == null) found = new List<WeatheringApi.DrawingEntry>();
                found.Add(all[i]);
            }
            drawings[thingClass] = found;
            return found;
        }

        private static void Planes(Building building, List<MovingPlane> into)
        {
            Word word = WordOf(building.def);
            if (word.extras != null)
            {
                Rot4 rot = building.Rotation;
                Quaternion turn = rot.AsQuat;
                Vector3 at = building.DrawPos;
                for (int i = 0; i < word.extras.Count; i++)
                {
                    Graphic graphic = word.extras[i].graphic;
                    Material material = graphic.MatAt(rot, building);
                    if (material == null) continue;
                    Vector2 size = graphic.drawSize;
                    into.Add(new MovingPlane
                    {
                        material = material,
                        matrix = Matrix4x4.TRS(at + turn * word.extras[i].offset, turn, new Vector3(size.x, 1f, size.y)),
                        cells = Mathf.Max(0.01f, size.x * size.y),
                    });
                }
            }
            List<WeatheringApi.DrawingEntry> registered = DrawingsFor(building.GetType());
            if (registered == null) return;
            for (int i = 0; i < registered.Count; i++)
            {
                WeatheringApi.DrawingEntry entry = registered[i];
                told.Clear();
                try
                {
                    entry.drawing(building, told);
                }
                catch (Exception e)
                {
                    Log.Error("[Weathering] The drawing registered by " + entry.owner + " for " + entry.thingClass.FullName + " threw. It is switched off: " + e);
                    WeatheringApi.Drawings.Remove(entry);
                    Forget();
                    return;
                }
                for (int p = 0; p < told.Count; p++)
                {
                    WeatheringPlane plane = told[p];
                    if (plane.material == null) continue;
                    Matrix4x4 matrix = plane.matrix;
                    float cells = matrix.GetColumn(0).magnitude * matrix.GetColumn(2).magnitude;
                    into.Add(new MovingPlane { material = plane.material, matrix = matrix, mirrored = plane.mirrored, cells = Mathf.Max(0.01f, cells) });
                }
            }
        }

        private static string[] leftNames = new string[0];
        private static readonly HashSet<ThingDef> leftOut = new HashSet<ThingDef>();
        private static bool leftKnown = true;

        internal static int LeftOutCount { get { return leftNames.Length; } }

        private static string[] backNames = new string[0];
        private static readonly HashSet<ThingDef> putBack = new HashSet<ThingDef>();
        private static bool backKnown = true;
        private static int presetOut = -1;

        internal static int PutBackCount { get { return backNames.Length; } }

        internal static void LeaveOut(ICollection<string> names, bool weighAgain)
        {
            var next = new string[names != null ? names.Count : 0];
            if (names != null) names.CopyTo(next, 0);
            leftNames = next;
            leftOut.Clear();
            leftKnown = next.Length == 0;
            if (weighAgain) Tuning.Set(Tuning.Current);
        }

        internal static void LeaveOut(ICollection<string> names, ICollection<string> back, bool weighAgain)
        {
            var next = new string[back != null ? back.Count : 0];
            if (back != null) back.CopyTo(next, 0);
            backNames = next;
            putBack.Clear();
            backKnown = next.Length == 0;
            presetOut = -1;
            LeaveOut(names, weighAgain);
        }

        internal static bool LeftOutByDefault(ThingDef def)
        {
            WeatheringExtension extension = def != null ? def.GetModExtension<WeatheringExtension>() : null;
            return extension != null && extension.excludeByDefault;
        }

        private static bool PutBack(ThingDef def)
        {
            if (backNames.Length == 0) return false;
            if (!backKnown)
            {
                backKnown = true;
                putBack.Clear();
                for (int i = 0; i < backNames.Length; i++)
                {
                    ThingDef named = string.IsNullOrEmpty(backNames[i]) ? null : DefDatabase<ThingDef>.GetNamedSilentFail(backNames[i]);
                    if (named != null) putBack.Add(named);
                }
            }
            return putBack.Contains(def);
        }

        internal static int LeftOutByDefaultCount
        {
            get
            {
                if (presetOut >= 0) return presetOut;
                int count = 0;
                List<ThingDef> defs = DefDatabase<ThingDef>.AllDefsListForReading;
                for (int i = 0; i < defs.Count; i++)
                {
                    ThingDef def = defs[i];
                    if (def == null || def.category != ThingCategory.Building || !LeftOutByDefault(def) || PutBack(def)) continue;
                    if (Weatherable.KindOf(def) != Weatherable.Kind.None) count++;
                }
                presetOut = count;
                return count;
            }
        }

        private static string[] floorNames = new string[0];
        private static string[] floorBackNames = new string[0];
        private static readonly HashSet<TerrainDef> floorsOut = new HashSet<TerrainDef>();
        private static bool floorsKnown;
        private static int floorPresetOut = -1;

        internal static int FloorsLeftOutCount { get { return floorNames.Length; } }
        internal static int FloorsPutBackCount { get { return floorBackNames.Length; } }

        internal static void LeaveOutFloors(ICollection<string> names, bool weighAgain)
        {
            LeaveOutFloors(names, floorBackNames, weighAgain);
        }

        internal static void LeaveOutFloors(ICollection<string> names, ICollection<string> back, bool weighAgain)
        {
            var next = new string[names != null ? names.Count : 0];
            if (names != null) names.CopyTo(next, 0);
            var nextBack = new string[back != null ? back.Count : 0];
            if (back != null) back.CopyTo(nextBack, 0);
            floorNames = next;
            floorBackNames = nextBack;
            floorsOut.Clear();
            floorsKnown = false;
            floorPresetOut = -1;
            FloorFacts.LeftOut = FloorLeftOut;
            if (weighAgain) Tuning.Set(Tuning.Current);
        }

        internal static bool FloorLeftOutByDefault(TerrainDef def)
        {
            WeatheringExtension extension = def != null ? def.GetModExtension<WeatheringExtension>() : null;
            return extension != null && extension.excludeByDefault;
        }

        private static bool FloorExcluded(TerrainDef def)
        {
            WeatheringExtension extension = def != null ? def.GetModExtension<WeatheringExtension>() : null;
            return extension != null && extension.exclude;
        }

        private static bool FloorLeftOut(TerrainDef def)
        {
            if (!floorsKnown)
            {
                List<TerrainDef> terrains = DefDatabase<TerrainDef>.AllDefsListForReading;
                if (terrains.Count == 0) return false;
                floorsKnown = true;
                floorsOut.Clear();
                for (int i = 0; i < floorNames.Length; i++)
                {
                    TerrainDef named = string.IsNullOrEmpty(floorNames[i]) ? null : DefDatabase<TerrainDef>.GetNamedSilentFail(floorNames[i]);
                    if (named != null) floorsOut.Add(named);
                }
                var back = new HashSet<string>(floorBackNames);
                for (int i = 0; i < terrains.Count; i++)
                {
                    TerrainDef terrain = terrains[i];
                    if (terrain == null || !FloorFacts.Weathers(terrain)) continue;
                    if (FloorExcluded(terrain) || (FloorLeftOutByDefault(terrain) && !back.Contains(terrain.defName))) floorsOut.Add(terrain);
                }
                if (floorsOut.Count == 0 && FloorFacts.LeftOut == (Func<TerrainDef, bool>)FloorLeftOut) FloorFacts.LeftOut = null;
            }
            return floorsOut.Contains(def);
        }

        internal static int FloorsLeftOutByDefaultCount
        {
            get
            {
                if (floorPresetOut >= 0) return floorPresetOut;
                var back = new HashSet<string>(floorBackNames);
                int count = 0;
                List<TerrainDef> terrains = DefDatabase<TerrainDef>.AllDefsListForReading;
                for (int i = 0; i < terrains.Count; i++)
                {
                    TerrainDef terrain = terrains[i];
                    if (terrain == null || !FloorLeftOutByDefault(terrain) || back.Contains(terrain.defName)) continue;
                    if (FloorFacts.Weathers(terrain)) count++;
                }
                floorPresetOut = count;
                return count;
            }
        }

        private static string[] rimNames = new string[0];
        private static readonly HashSet<ThingDef> rimDefs = new HashSet<ThingDef>();
        private static bool rimKnown = true;

        internal static int OutlineOnlyCount { get { return rimNames.Length; } }

        internal static void KeepToOutline(ICollection<string> names, bool weighAgain)
        {
            var next = new string[names != null ? names.Count : 0];
            if (names != null) names.CopyTo(next, 0);
            rimNames = next;
            rimDefs.Clear();
            rimKnown = next.Length == 0;
            OverlayMaterials.RimOnly = next.Length == 0 ? (Func<ThingDef, bool>)null : KeptToOutline;
            if (weighAgain) Tuning.Set(Tuning.Current);
        }

        private static bool KeptToOutline(ThingDef def)
        {
            if (!rimKnown)
            {
                rimKnown = true;
                rimDefs.Clear();
                for (int i = 0; i < rimNames.Length; i++)
                {
                    ThingDef named = string.IsNullOrEmpty(rimNames[i]) ? null : DefDatabase<ThingDef>.GetNamedSilentFail(rimNames[i]);
                    if (named != null) rimDefs.Add(named);
                }
            }
            return rimDefs.Contains(def);
        }

        private static bool LeftOut(ThingDef def)
        {
            if (!leftKnown)
            {
                leftKnown = true;
                leftOut.Clear();
                for (int i = 0; i < leftNames.Length; i++)
                {
                    ThingDef named = string.IsNullOrEmpty(leftNames[i]) ? null : DefDatabase<ThingDef>.GetNamedSilentFail(leftNames[i]);
                    if (named != null) leftOut.Add(named);
                }
            }
            return leftOut.Contains(def);
        }

        private static bool LooseLeftOut(ThingDef def)
        {
            if (leftNames.Length != 0 && LeftOut(def)) return true;
            WeatheringExtension extension = def.GetModExtension<WeatheringExtension>();
            return extension != null && (extension.exclude || (extension.excludeByDefault && !PutBack(def)));
        }

        private static Amounts Adjust(Building building, Amounts amounts)
        {
            if (leftNames.Length != 0 && LeftOut(building.def)) return default(Amounts);
            WeatheringExtension extension = building.def.GetModExtension<WeatheringExtension>();
            if (extension != null)
            {
                if (extension.exclude) return default(Amounts);
                if (extension.excludeByDefault && !PutBack(building.def)) return default(Amounts);
                amounts.moss = Scale(amounts.moss, extension.mossFactor);
                amounts.grime = Scale(amounts.grime, extension.grimeFactor);
                amounts.soot = Scale(amounts.soot, extension.sootFactor);
                amounts.rust = Scale(amounts.rust, extension.rustFactor);
                amounts.dust = Scale(amounts.dust, extension.dustFactor);
                amounts.ivy = Scale(amounts.ivy, extension.mossFactor);
            }
            List<WeatheringApi.FactorEntry> factors = WeatheringApi.Factors;
            if (factors.Count == 0) return amounts;
            WeatheringAmounts given = ToPublic(amounts);
            WeatheringAmounts before = given;
            for (int i = 0; i < factors.Count; i++)
            {
                WeatheringApi.FactorEntry entry = factors[i];
                try
                {
                    entry.factor(building, ref given);
                }
                catch (Exception e)
                {
                    Log.Error("[Weathering] The factor registered by " + entry.owner + " threw. It is switched off: " + e);
                    factors.RemoveAt(i);
                    i--;
                }
            }
            return new Amounts(Amounts.FromUnit(given.moss), Amounts.FromUnit(given.grime), Amounts.FromUnit(given.soot), Amounts.FromUnit(given.rust), Amounts.FromUnit(given.dust),
                IvyAfter(amounts.ivy, before, given));
        }

        private static byte IvyAfter(byte ivy, WeatheringAmounts before, WeatheringAmounts after)
        {
            if (ivy == 0) return 0;
            if (before.moss > 0f) return Amounts.FromUnit(ivy / 255f * (after.moss / before.moss));
            bool had = before.grime > 0f || before.soot > 0f || before.rust > 0f || before.dust > 0f;
            bool has = after.moss > 0f || after.grime > 0f || after.soot > 0f || after.rust > 0f || after.dust > 0f;
            return had && !has ? (byte)0 : ivy;
        }

        private static int KindOfStuff(ThingDef stuff)
        {
            WeatheringExtension extension = stuff.GetModExtension<WeatheringExtension>();
            if (extension == null) return -1;
            switch (extension.stuffKind)
            {
                case WeatheringMaterial.Other: return (int)MaterialKind.Other;
                case WeatheringMaterial.Wood: return (int)MaterialKind.Wood;
                case WeatheringMaterial.Stone: return (int)MaterialKind.Stone;
                case WeatheringMaterial.RustingMetal: return (int)MaterialKind.RustingMetal;
                case WeatheringMaterial.Metal: return (int)MaterialKind.Metal;
                case WeatheringMaterial.Fabric: return (int)MaterialKind.Fabric;
                case WeatheringMaterial.Leather: return (int)MaterialKind.Leather;
                default: return -1;
            }
        }

        private static float[] ScaleOfStuff(ThingDef stuff)
        {
            WeatheringExtension extension = stuff.GetModExtension<WeatheringExtension>();
            if (extension == null || (extension.stuffMossFactor == 1f && extension.stuffGrimeFactor == 1f && extension.stuffDustFactor == 1f)) return null;
            return new[] { extension.stuffMossFactor, extension.stuffGrimeFactor, extension.stuffDustFactor };
        }

        private static float RustOfStuff(ThingDef stuff)
        {
            WeatheringExtension extension = stuff.GetModExtension<WeatheringExtension>();
            return extension != null ? extension.stuffRustFactor : -1f;
        }

        private static byte Scale(byte amount, float factor)
        {
            return Amounts.FromUnit(amount / 255f * factor);
        }

        private static WeatheringAmounts ToPublic(Amounts amounts)
        {
            return new WeatheringAmounts
            {
                moss = amounts.moss / 255f,
                grime = amounts.grime / 255f,
                soot = amounts.soot / 255f,
                rust = amounts.rust / 255f,
                dust = amounts.dust / 255f,
            };
        }

        private static bool Shown(Thing thing, out Building building, out MapDrawLayer_WeatheringDriver.Moment moment, out Amounts found)
        {
            building = thing as Building;
            moment = default(MapDrawLayer_WeatheringDriver.Moment);
            found = default(Amounts);
            if (building == null || !building.Spawned || !Tuning.Current.enabled) return false;
            Map map = building.Map;
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null || Weatherable.KindOf(building.def) == Weatherable.Kind.None) return false;
            moment = driver.Now();
            int id = building.thingIDNumber;
            for (int p = 0; p < Places.Count; p++)
            {
                Amounts kept;
                int sides;
                if (!driver.Memory.TryPeek(Places.Key(id, (Place)p), out kept, out sides) || (sides & 15) == 0) continue;
                found = WeatheringModel.Edited(building, (Place)p, moment.facts, WeatheringModel.Weathered(kept, moment.weather, (Place)p));
                return true;
            }
            Place place;
            if (!Weatherable.MostOpenPlace(building, out place)) return false;
            found = WeatheringModel.Edited(building, place, moment.facts,
                WeatheringModel.Weathered(WeatheringModel.AmountsFor(building, place, moment.facts, moment.epochTick), moment.weather, place));
            return true;
        }

        private static WeatheringAmounts AmountsFor(Thing thing)
        {
            Building building = null;
            try
            {
                MapDrawLayer_WeatheringDriver.Moment moment;
                Amounts found;
                if (!Shown(thing, out building, out moment, out found)) return default(WeatheringAmounts);
                sootSources.Clear();
                SootFacts.Collect(building.Map, CellRect.CenteredOn(building.Position, Mathf.CeilToInt(SootRule.MaxDistance)), moment.facts, sootSources);
                found.soot = WeatheringModel.SootFor(building, building.Position, sootSources, moment.facts, moment.epochTick, false);
                return ToPublic(found);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Reading what " + (building != null ? building.def.defName : "a thing") + " shows for another mod failed: " + e,
                    unchecked((int)0x57580361 ^ (building != null ? building.def.shortHash : 0)));
                return default(WeatheringAmounts);
            }
        }

        private static float IvyFor(Thing thing)
        {
            Building building = null;
            try
            {
                MapDrawLayer_WeatheringDriver.Moment moment;
                Amounts found;
                return Shown(thing, out building, out moment, out found) ? found.ivy / 255f : 0f;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Reading the ivy " + (building != null ? building.def.defName : "a thing") + " shows for another mod failed: " + e,
                    unchecked((int)0x57580364 ^ (building != null ? building.def.shortHash : 0)));
                return 0f;
            }
        }

        private static void Invalidate(Map map, CellRect rect)
        {
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver != null) driver.Invalidate(rect);
        }
    }
}
