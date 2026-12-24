using System;
using System.Collections.Generic;
using Verse;
using Weathering.Core;
using Weathering.Sources;

namespace Weathering.Model
{
    internal static class WeatheringModel
    {
        internal static Amounts? Forced;
        internal static int AgeOffsetTicks;
        internal static int AgeOffsetMaxId = int.MaxValue;
        internal static int AgeOffsetSinceTick = int.MaxValue;
        internal static float? WetnessOverride;
        internal static float? WarmthOverride;
        internal static float? DrynessOverride;
        internal static float? ChillOverride;
        internal static float? HeatOverride;
        internal static bool? SandlessOverride;
        internal static bool? AirlessOverride;
        internal static bool? UndergroundOverride;
        internal static Aftermath? AftermathOverride;

        internal static Func<ThingDef, float> StuffRust = null;
        internal static Func<ThingDef, int> StuffKind = null;
        internal static Func<ThingDef, float[]> StuffScale = null;
        internal static Func<ThingDef, bool> RustFromCost = null;

        internal static Func<ThingDef, bool> LeftOut = null;

        internal static Func<Building, Amounts, Amounts> Adjust = null;

        internal static bool Allowed(Place place, Owner owner, MapFacts facts)
        {
            Tuning tuning = Tuning.Current;
            if (PlaceRule.AllOn(tuning)) return true;
            return PlaceRule.Owned(owner, tuning) && PlaceRule.Allowed(place, AirlessOverride ?? facts.airless, UndergroundOverride ?? facts.underground, tuning);
        }

        internal static Amounts AmountsFor(Building building, Place place, MapFacts facts, int epochTick, int notBefore = -1)
        {
            return AmountsFor(building, place, facts, epochTick, notBefore, -1, false, default(PlacePast));
        }

        internal static Amounts AmountsFor(Building building, Place place, MapFacts facts, int epochTick, int notBefore, int sides)
        {
            return AmountsFor(building, place, facts, epochTick, notBefore, sides < 0 ? 0 : sides, true, default(PlacePast));
        }

        internal static Amounts AmountsFor(Building building, Place place, MapFacts facts, int epochTick, int notBefore, PlacePast past)
        {
            return AmountsFor(building, place, facts, epochTick, notBefore, -2, false, past);
        }

        private static Amounts AmountsFor(Building building, Place place, MapFacts facts, int epochTick, int notBefore, int sides, bool given, PlacePast past)
        {
            Tuning tuning = Tuning.Current;
            if (!tuning.enabled) return default(Amounts);

            Amounts amounts;
            Amounts? forced = Forced;
            if (forced.HasValue)
            {
                amounts = forced.Value;
                if (!tuning.moss) amounts.moss = 0;
                if (!tuning.grime) amounts.grime = 0;
                if (!tuning.soot) amounts.soot = 0;
                if (!tuning.rust) amounts.rust = 0;
                if (!tuning.dust) amounts.dust = 0;
                if (!tuning.ivy) amounts.ivy = 0;
                if (!Allowed(place, Weatherable.OwnerOf(building), facts)) amounts = default(Amounts);
                if (notBefore > epochTick) amounts = default(Amounts);
            }
            else
            {
                amounts = Aged(building, place, facts, epochTick, notBefore, sides, given, past, tuning);
                if (tuning.ivy && UnityData.IsInMainThread && MapFacts.IvyKept(building))
                {
                    MapFacts.ForIvy = true;
                    try
                    {
                        amounts.ivy = Aged(building, place, facts, epochTick, notBefore, sides, given, past, tuning).ivy;
                    }
                    finally
                    {
                        MapFacts.ForIvy = false;
                    }
                }
            }
            Func<Building, Amounts, Amounts> adjust = Adjust;
            return adjust != null ? adjust(building, amounts) : amounts;
        }

        private static Amounts Aged(Building building, Place place, MapFacts facts, int epochTick, int notBefore, int sides, bool given, PlacePast past, Tuning tuning)
        {
            Moved moved;
            AmountInput input = InputFor(building, place, facts, epochTick, notBefore, out moved);
            if (sides == -2) return AmountModel.Compute(input, tuning, Shifted(past, moved), AmountModel.SinceTick(input, epochTick), epochTick);
            return Seen(building, place, given ? sides : -1, input, tuning, epochTick, moved);
        }

        internal static Amounts AmountsForBridge(Map map, IntVec3 cell, Place place, MapFacts facts, int epochTick)
        {
            Tuning tuning = Tuning.Current;
            if (!tuning.enabled) return default(Amounts);
            Amounts? forced = Forced;
            if (forced.HasValue)
            {
                Amounts amounts = forced.Value;
                if (!tuning.moss) amounts.moss = 0;
                if (!tuning.grime) amounts.grime = 0;
                if (!tuning.dust) amounts.dust = 0;
                if (!tuning.ivy) amounts.ivy = 0;
                return Allowed(place, Weatherable.OwnerOf(map), facts) ? amounts : default(Amounts);
            }
            Func<Map, IntVec3, int> noted = MapFacts.BridgeLaidTick;
            int laid = noted != null ? noted(map, cell) : -1;
            Owner owner = Weatherable.OwnerOf(map);
            TerrainDef terrain = map.terrainGrid.FoundationAt(cell);
            if (terrain == null || !terrain.bridge) terrain = map.terrainGrid.TerrainAt(cell);
            MaterialFactors made = terrain != null ? MaterialOf(terrain) : MaterialFactors.Plain;
            int from = laid >= 0 ? laid : facts.generationTick;
            float offsetDays = from <= AgeOffsetSinceTick ? AgeOffsetTicks / (float)Schedule.TicksPerDay : 0f;
            float age = Schedule.AgeDays(epochTick, from) + offsetDays;
            bool ancient = false;
            if (laid < 0)
            {
                if (owner == Owner.Faction) age += facts.SettlementDays();
                else if (owner == Owner.Ruin) ancient = true;
            }
            float unedited = age;
            Edit cellEdit = Edits.None ? null : Edits.OfCell(map, cell);
            age = CellAge(map, cell, age);
            var moved = new Moved { offsetDays = offsetDays, editDays = age - unedited, editTick = cellEdit != null ? cellEdit.ageTick : int.MinValue };
            var input = new AmountInput
            {
                ageDays = age,
                ancient = ancient,
                owner = owner,
                place = place,
                wetness = WetnessOverride ?? facts.wetness,
                warmth = WarmthOverride ?? facts.warmth,
                dryness = DrynessOverride ?? facts.dryness,
                heat = HeatOverride ?? facts.heat,
                sandless = SandlessOverride ?? facts.sandless,
                dryGround = WetnessOverride.HasValue ? 0f : facts.dryGround,
                winter = WarmthOverride.HasValue ? 0f : facts.winter,
                airless = AirlessOverride ?? facts.airless,
                underground = UndergroundOverride ?? facts.underground,
                material = true,
                mossFactor = made.moss,
                grimeFactor = made.grime,
                dustFactor = made.dust,
                seed = FloorRule.CellSeed(cell.x, cell.z),
            };
            return AmountModel.Compute(input, tuning, Shifted(PastAt(map, cell), moved), AmountModel.SinceTick(input, epochTick), epochTick);
        }

        internal static Amounts AmountsForLoose(ThingDef def, MaterialKind byRule, Map map, IntVec3 cell, Place place, MapFacts facts, int epochTick, int placed)
        {
            Tuning tuning = Tuning.Current;
            if (!tuning.enabled) return default(Amounts);
            Func<ThingDef, bool> leftOut = LeftOut;
            if (leftOut != null && leftOut(def)) return default(Amounts);
            Owner owner = Weatherable.OwnerOf(map);
            MaterialFactors made = MaterialOfLoose(def, byRule);
            Amounts? forced = Forced;
            if (forced.HasValue)
            {
                Amounts amounts = forced.Value;
                amounts.soot = 0;
                if (!tuning.moss) amounts.moss = 0;
                if (!tuning.grime) amounts.grime = 0;
                if (!tuning.rust || !(made.rust > 0f)) amounts.rust = 0;
                if (!tuning.dust) amounts.dust = 0;
                if (!tuning.ivy) amounts.ivy = 0;
                return Allowed(place, owner, facts) ? amounts : default(Amounts);
            }
            bool withMap = placed < 0;
            int from = withMap ? facts.generationTick : placed;
            float offsetDays = from <= AgeOffsetSinceTick ? AgeOffsetTicks / (float)Schedule.TicksPerDay : 0f;
            float age = Schedule.AgeDays(epochTick, from) + offsetDays;
            bool ancient = false;
            if (withMap)
            {
                if (AgeRule.LooseAged(owner)) ancient = true;
                else age += facts.SettlementDays();
            }
            float unedited = age;
            Edit cellEdit = Edits.None ? null : Edits.OfCell(map, cell);
            age = CellAge(map, cell, age);
            var moved = new Moved { offsetDays = offsetDays, editDays = age - unedited, editTick = cellEdit != null ? cellEdit.ageTick : int.MinValue };
            var input = new AmountInput
            {
                ageDays = age,
                ancient = ancient,
                owner = owner,
                place = place,
                wetness = WetnessOverride ?? facts.wetness,
                warmth = WarmthOverride ?? facts.warmth,
                dryness = DrynessOverride ?? facts.dryness,
                heat = HeatOverride ?? facts.heat,
                sandless = SandlessOverride ?? facts.sandless,
                dryGround = WetnessOverride.HasValue ? 0f : facts.dryGround,
                winter = WarmthOverride.HasValue ? 0f : facts.winter,
                airless = AirlessOverride ?? facts.airless,
                underground = UndergroundOverride ?? facts.underground,
                rustFactor = made.rust,
                material = true,
                mossFactor = made.moss,
                grimeFactor = made.grime,
                dustFactor = made.dust,
                seed = FloorRule.CellSeed(cell.x, cell.z),
            };
            Amounts answer = AmountModel.Compute(input, tuning, Shifted(PastAt(map, cell), moved), AmountModel.SinceTick(input, epochTick), epochTick);
            answer.soot = 0;
            return answer;
        }

        internal static Aftermath WeatherOf(Map map)
        {
            Aftermath? forced = AftermathOverride;
            return forced.HasValue ? forced.Value : WeatherRule.Read(WeatherFacts.Read(map));
        }

        internal static Amounts Weathered(Amounts settled, Aftermath weather, Place place)
        {
            if (place != Place.Sky || !weather.Any || Forced.HasValue) return settled;
            if (settled.rust == 0 && settled.dust == 0 && settled.grime == 0) return settled;
            return WeatherRule.Apply(settled, weather);
        }

        internal static byte SootFor(Building thing, IntVec3 at, List<SootSource> sources, MapFacts facts, int epochTick, bool burned, int salt = 0)
        {
            byte soot = NaturalSoot(thing, at, sources, facts, epochTick, burned, salt);
            return Edits.None ? soot : EditedSoot(thing, at, facts, soot);
        }

        private static byte NaturalSoot(Building thing, IntVec3 at, List<SootSource> sources, MapFacts facts, int epochTick, bool burned, int salt)
        {
            Tuning tuning = Tuning.Current;
            if (!tuning.enabled || !tuning.soot) return 0;
            if (SootFacts.HearthHeat(thing.def) > 0f) return 0;
            if (!PlaceRule.AllOn(tuning))
            {
                Map on = thing.Map;
                if (on != null && at.InBounds(on) && !Allowed(Weatherable.PlaceOf(on, at), Weatherable.OwnerOf(thing), facts)) return 0;
            }
            byte value;
            Amounts? forced = Forced;
            if (forced.HasValue)
            {
                value = forced.Value.soot;
            }
            else
            {
                Map map = thing.Map;
                if (map == null || !at.InBounds(map)) return 0;
                float living = 0f, fire = 0f;
                if (sources != null && sources.Count > 0)
                {
                    int spawned = facts.SpawnTick(thing);
                    float began;
                    bool aged = facts.Aged(thing, ref spawned, out began);
                    SootFacts.At(sources, map, at, spawned, aged, epochTick,
                        thing.thingIDNumber <= AgeOffsetMaxId ? AgeOffsetTicks / (float)Schedule.TicksPerDay : 0f, AgeOffsetMaxId, out living, out fire);
                }
                if (living <= 0f && fire <= 0f && !burned) return 0;
                value = SootRule.Compute(new SootInput
                {
                    living = living,
                    fire = fire,
                    burned = burned,
                    roofed = map.roofGrid.Roofed(at),
                    seed = thing.thingIDNumber * 31 + salt,
                }, tuning);
            }
            if (value == 0) return 0;
            Func<Building, Amounts, Amounts> adjust = Adjust;
            return adjust != null ? adjust(thing, new Amounts(0, 0, value, 0)).soot : value;
        }

        internal static Amounts Edited(Building building, Place place, MapFacts facts, Amounts shown)
        {
            if (Edits.None) return shown;
            Edit edit = Edits.OfThing(building.Map, building.thingIDNumber);
            if (edit == null || !edit.ChannelsTouched) return shown;
            Tuning tuning = Tuning.Current;
            if (!tuning.enabled || !Allowed(place, Weatherable.OwnerOf(building), facts)) return shown;
            Amounts edited = Said(building, EditRule.Switched(EditRule.Apply(shown, edit), tuning));
            edited.soot = shown.soot;
            return edited;
        }

        private static byte EditedSoot(Building thing, IntVec3 at, MapFacts facts, byte soot)
        {
            Edit edit = Edits.OfThing(thing.Map, thing.thingIDNumber);
            if (edit == null || !edit.ChannelsTouched) return soot;
            Tuning tuning = Tuning.Current;
            if (!tuning.enabled || !tuning.soot || SootFacts.HearthHeat(thing.def) > 0f) return soot;
            Map map = thing.Map;
            if (map == null || !at.InBounds(map) || !Allowed(Weatherable.PlaceOf(map, at), Weatherable.OwnerOf(thing), facts)) return soot;
            return Said(thing, new Amounts(0, 0, EditRule.Apply(soot, edit, EditRule.Soot), 0)).soot;
        }

        internal static Amounts EditedCell(Map map, IntVec3 cell, Place place, MapFacts facts, Amounts shown, ThingDef def = null)
        {
            if (Edits.None) return shown;
            Edit edit = Edits.OfCell(map, cell);
            if (edit == null || !edit.ChannelsTouched) return shown;
            Tuning tuning = Tuning.Current;
            if (!tuning.enabled || !Allowed(place, Weatherable.OwnerOf(map), facts)) return shown;
            Func<ThingDef, bool> leftOut = LeftOut;
            if (def != null && leftOut != null && leftOut(def)) return shown;
            return EditRule.Switched(EditRule.Apply(shown, edit), tuning);
        }

        internal static bool Edited(Thing thing)
        {
            if (Edits.None) return false;
            Edit edit = Edits.OfThing(thing.Map, thing.thingIDNumber);
            return edit != null && edit.ChannelsTouched;
        }

        internal static bool EditedAt(Map map, IntVec3 cell)
        {
            if (Edits.None) return false;
            Edit edit = Edits.OfCell(map, cell);
            return edit != null && edit.ChannelsTouched;
        }

        private static float CellAge(Map map, IntVec3 cell, float age)
        {
            if (Edits.None) return age;
            Edit edit = Edits.OfCell(map, cell);
            return edit != null && edit.AgeTouched ? EditRule.AgeDays(age, edit) : age;
        }

        private static Amounts Said(Building building, Amounts amounts)
        {
            Func<Building, Amounts, Amounts> adjust = Adjust;
            if (adjust == null) return amounts;
            Amounts word = adjust(building, new Amounts(255, 255, 255, 255, 255, 255));
            if (word.moss < Channel.MinVisible) amounts.moss = 0;
            if (word.grime < Channel.MinVisible) amounts.grime = 0;
            if (word.soot < Channel.MinVisible) amounts.soot = 0;
            if (word.rust < Channel.MinVisible) amounts.rust = 0;
            if (word.dust < Channel.MinVisible) amounts.dust = 0;
            if (word.ivy < Channel.MinVisible) amounts.ivy = 0;
            return amounts;
        }

        private static float RustOfMaterial(ThingDef material)
        {
            Func<ThingDef, float> stuffRust = StuffRust;
            return MaterialRule.Rustiness(stuffRust != null ? stuffRust(material) : -1f, SaidKind(material), BuildingState.RustFactor(material) > 0f);
        }

        private static int SaidKind(ThingDef material)
        {
            Func<ThingDef, int> stuffKind = StuffKind;
            return stuffKind != null ? stuffKind(material) : -1;
        }

        private static MaterialKind KindOfMaterial(ThingDef material, float rustiness)
        {
            return MaterialRule.Kind(SaidKind(material), BuildingState.KindOf(material, rustiness), rustiness);
        }

        private static readonly Dictionary<ThingDef, MaterialFactors> ofStuff = new Dictionary<ThingDef, MaterialFactors>();
        private static readonly Dictionary<ThingDef, MaterialFactors> ofDef = new Dictionary<ThingDef, MaterialFactors>();
        private static readonly Dictionary<TerrainDef, MaterialFactors> ofTerrain = new Dictionary<TerrainDef, MaterialFactors>();
        private static readonly Dictionary<ThingDef, MaterialFactors> ofLoose = new Dictionary<ThingDef, MaterialFactors>();
        private static int materialsTuned = -1;

        internal static void ForgetCosts()
        {
            ofStuff.Clear();
            ofDef.Clear();
            ofTerrain.Clear();
            ofLoose.Clear();
        }

        private static void MaterialsFresh()
        {
            if (materialsTuned == Tuning.Version) return;
            materialsTuned = Tuning.Version;
            ForgetCosts();
        }

        private static MaterialFactors OfMaterial(ThingDef material)
        {
            MaterialFactors factors;
            if (ofStuff.TryGetValue(material, out factors)) return factors;
            float rustiness = RustOfMaterial(material);
            factors = MaterialRule.Of(KindOfMaterial(material, rustiness), rustiness, Tuning.Current);
            Func<ThingDef, float[]> scale = StuffScale;
            float[] said = scale != null ? scale(material) : null;
            if (said != null && said.Length >= 3) factors = MaterialRule.Scaled(factors, said[0], said[1], said[2]);
            ofStuff[material] = factors;
            return factors;
        }

        private static MaterialFactors OfCosts(List<ThingDefCountClass> costs, bool rusts)
        {
            MaterialFactors factors = MaterialFactors.Plain;
            bool any = false;
            if (costs != null)
            {
                for (int i = 0; i < costs.Count; i++)
                {
                    ThingDef material = costs[i] != null ? costs[i].thingDef : null;
                    if (material == null) continue;
                    float rustiness = RustOfMaterial(material);
                    if (KindOfMaterial(material, rustiness) == MaterialKind.Other) continue;
                    MaterialFactors of = OfMaterial(material);
                    factors = any ? MaterialRule.Furthest(factors, of) : of;
                    any = true;
                }
            }
            if (!rusts) factors.rust = 0f;
            return factors;
        }

        internal static MaterialFactors MaterialOf(Building building)
        {
            MaterialsFresh();
            ThingDef stuff = building.Stuff;
            return stuff != null ? OfMaterial(stuff) : MaterialOf(building.def);
        }

        internal static MaterialFactors MaterialOf(ThingDef def)
        {
            MaterialsFresh();
            MaterialFactors factors;
            if (ofDef.TryGetValue(def, out factors)) return factors;
            Func<ThingDef, bool> fromCost = RustFromCost;
            factors = OfCosts(def.CostList, fromCost == null || fromCost(def));
            ofDef[def] = factors;
            return factors;
        }

        internal static MaterialKind KindOfStuff(ThingDef stuff)
        {
            return KindOfMaterial(stuff, RustOfMaterial(stuff));
        }

        internal static MaterialFactors MaterialOfStuff(ThingDef stuff)
        {
            MaterialsFresh();
            return OfMaterial(stuff);
        }

        internal static MaterialFactors MaterialOfLoose(ThingDef def, MaterialKind byRule)
        {
            MaterialsFresh();
            MaterialFactors factors;
            if (ofLoose.TryGetValue(def, out factors)) return factors;
            int said = SaidKind(def);
            Func<ThingDef, float> stuffRust = StuffRust;
            float rustiness = MaterialRule.Rustiness(stuffRust != null ? stuffRust(def) : -1f, said >= 0 ? said : (int)byRule, false);
            factors = MaterialRule.Of(MaterialRule.Kind(said, byRule, rustiness), rustiness, Tuning.Current);
            Func<ThingDef, float[]> scale = StuffScale;
            float[] word = scale != null ? scale(def) : null;
            if (word != null && word.Length >= 3) factors = MaterialRule.Scaled(factors, word[0], word[1], word[2]);
            ofLoose[def] = factors;
            return factors;
        }

        internal static MaterialFactors MaterialOf(TerrainDef terrain)
        {
            MaterialsFresh();
            MaterialFactors factors;
            if (ofTerrain.TryGetValue(terrain, out factors)) return factors;
            factors = OfCosts(terrain.CostList, false);
            ofTerrain[terrain] = factors;
            return factors;
        }

        internal static void ClimateOf(MapFacts facts, out float wetness, out float warmth, out float dryness, out float chill)
        {
            wetness = WetnessOverride ?? (facts != null ? facts.wetness : 0.5f);
            warmth = WarmthOverride ?? (facts != null ? facts.yearWarmth : 1f);
            dryness = DrynessOverride ?? (facts != null ? facts.dryness : 0f);
            chill = ChillOverride ?? (WarmthOverride.HasValue || facts == null ? 0f : facts.chill);
        }

        private struct Moved
        {
            public float offsetDays, editDays;
            public int editTick;
        }

        private static PlacePast Shifted(PlacePast past, Moved moved)
        {
            if (past.count == 0 || (moved.offsetDays == 0f && moved.editDays == 0f)) return past;
            return past.Shifted((long)Math.Round(moved.offsetDays * (double)Schedule.TicksPerDay), AgeOffsetSinceTick,
                (long)Math.Round(moved.editDays * (double)Schedule.TicksPerDay), moved.editTick);
        }

        internal static PlacePast PastAt(Map map, IntVec3 cell)
        {
            Func<Map, IntVec3, PlacePast> pastAt = MapFacts.PastAt;
            if (pastAt == null || map == null || !cell.InBounds(map) || !UnityData.IsInMainThread) return default(PlacePast);
            PlacePast past = pastAt(map, cell);
            past.holed = Tuning.Current.ivy && Weatherable.RoomHoled(map, cell);
            return past;
        }

        private static readonly IntVec3[] seenCells = new IntVec3[16];
        private static readonly PlacePast[] seenPasts = new PlacePast[16];

        private static int SeenFrom(Building building, Place place, int sides, Map map)
        {
            IntVec3 at = building.Position;
            Weatherable.Kind kind = Weatherable.KindOf(building.def);
            if (kind == Weatherable.Kind.Wall)
            {
                if (sides < 0)
                {
                    int sky, porch, soil, indoor;
                    Weatherable.SidesByPlace(building, Weatherable.ExposedSides(building), out sky, out porch, out soil, out indoor);
                    sides = place == Place.Sky ? sky : place == Place.Porch ? porch : place == Place.IndoorSoil ? soil : indoor;
                }
                int n = 0;
                for (int i = 0; i < 4; i++)
                    if ((sides & (1 << i)) != 0) seenCells[n++] = at + GenAdj.CardinalDirections[i];
                if (n > 0) return n;
            }
            else if (kind == Weatherable.Kind.Door)
            {
                IntVec3 step = building.Rotation.IsVertical ? new IntVec3(0, 0, 1) : new IntVec3(1, 0, 0);
                int n = 0;
                foreach (IntVec3 cell in building.OccupiedRect())
                {
                    if (!cell.InBounds(map) || n > seenCells.Length - 3) continue;
                    if (!map.roofGrid.Roofed(cell))
                    {
                        if (place == Place.Sky) seenCells[n++] = cell;
                        continue;
                    }
                    if (Weatherable.PlaceOf(map, cell + step) == place) seenCells[n++] = cell + step;
                    if (Weatherable.PlaceOf(map, cell - step) == place) seenCells[n++] = cell - step;
                }
                if (n > 0) return n;
            }
            seenCells[0] = at;
            return 1;
        }

        private static Amounts Seen(Building building, Place place, int sides, AmountInput input, Tuning tuning, int epochTick, Moved moved)
        {
            Map map = building.Map;
            if (MapFacts.PastAt == null || map == null || !UnityData.IsInMainThread) return AmountModel.Compute(input, tuning);
            int cells = SeenFrom(building, place, sides, map);
            int since = AmountModel.SinceTick(input, epochTick);
            int pasts = 0;
            bool plain = false;
            for (int i = 0; i < cells; i++)
            {
                PlacePast past = Shifted(PastAt(map, seenCells[i]), moved);
                if (AmountModel.FirstChange(past, since) < 0 && !past.holed)
                {
                    plain = true;
                    continue;
                }
                bool known = false;
                for (int k = 0; k < pasts && !known; k++) known = seenPasts[k].Same(past);
                if (!known) seenPasts[pasts++] = past;
            }
            Amounts amounts = plain || pasts == 0 ? AmountModel.Compute(input, tuning) : default(Amounts);
            for (int k = 0; k < pasts; k++) amounts = Amounts.Larger(amounts, AmountModel.Compute(input, tuning, seenPasts[k], since, epochTick));
            return amounts;
        }

        internal static AmountInput InputFor(Building building, Place place, MapFacts facts, int epochTick, int notBefore = -1)
        {
            Moved moved;
            return InputFor(building, place, facts, epochTick, notBefore, out moved);
        }

        private static AmountInput InputFor(Building building, Place place, MapFacts facts, int epochTick, int notBefore, out Moved moved)
        {
            int spawned = facts.SpawnTick(building);
            Owner owner = Weatherable.OwnerOf(building);
            float start;
            bool ancient = facts.Aged(building, ref spawned, out start);
            float added = building.thingIDNumber <= AgeOffsetMaxId && spawned <= AgeOffsetSinceTick ? AgeOffsetTicks / (float)Schedule.TicksPerDay : 0f;
            float age = Schedule.AgeDays(epochTick, spawned) + added;
            if (ancient && owner == Owner.Faction)
            {
                ancient = false;
                age = facts.SettlementDays() + Schedule.AgeDays(epochTick, facts.generationTick) + added;
            }
            Edit edit = Edits.None ? null : Edits.OfThing(building.Map, building.thingIDNumber);
            bool aged = edit != null && edit.AgeTouched;
            moved = new Moved { offsetDays = added };
            if (aged)
            {
                float was = age;
                age = EditRule.AgeDays(age, edit);
                moved.editDays = age - was;
                moved.editTick = edit.ageTick;
            }
            if (notBefore >= 0 && (ancient || start > 0f || spawned < notBefore))
            {
                ancient = false;
                start = 0f;
                age = Schedule.AgeDays(epochTick, notBefore);
                moved = default(Moved);
            }
            MaterialFactors made = MaterialOf(building);
            int landed = MapFacts.GrowthTick(building);
            bool shipped = landed != ShipLedger.None;
            float landedDays = 0f;
            if (shipped)
            {
                landedDays = Schedule.AgeDays(epochTick, landed)
                    + (building.thingIDNumber <= AgeOffsetMaxId && landed < AgeOffsetSinceTick ? AgeOffsetTicks / (float)Schedule.TicksPerDay : 0f);
                if (aged) landedDays = EditRule.AgeDays(landedDays, edit);
            }
            return new AmountInput
            {
                ageDays = age,
                ancient = ancient,
                overgrown = ancient && !MapFacts.PlayersFromStart(building),
                start = start,
                shipped = shipped,
                landedDays = landedDays,
                owner = owner,
                place = place,
                wetness = WetnessOverride ?? facts.wetness,
                warmth = WarmthOverride ?? facts.warmth,
                dryness = DrynessOverride ?? facts.dryness,
                heat = HeatOverride ?? facts.heat,
                sandless = SandlessOverride ?? facts.sandless,
                dryGround = WetnessOverride.HasValue ? 0f : facts.dryGround,
                winter = WarmthOverride.HasValue ? 0f : facts.winter,
                burning = BuildingState.Burning(building),
                airless = AirlessOverride ?? facts.airless,
                underground = UndergroundOverride ?? facts.underground,
                rustFactor = made.rust,
                material = true,
                mossFactor = made.moss,
                grimeFactor = made.grime,
                dustFactor = made.dust,
                seed = building.thingIDNumber,
            };
        }
    }
}
