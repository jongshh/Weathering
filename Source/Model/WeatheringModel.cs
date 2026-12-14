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
                amounts = AmountModel.Compute(InputFor(building, place, facts, epochTick, notBefore), tuning);
            }
            Func<Building, Amounts, Amounts> adjust = Adjust;
            return adjust != null ? adjust(building, amounts) : amounts;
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
            float age = Schedule.AgeDays(epochTick, from) + (from <= AgeOffsetSinceTick ? AgeOffsetTicks / (float)Schedule.TicksPerDay : 0f);
            bool ancient = false;
            if (laid < 0)
            {
                if (owner == Owner.Faction) age += facts.SettlementDays();
                else if (owner == Owner.Ruin) ancient = true;
            }
            return AmountModel.Compute(new AmountInput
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
            }, tuning);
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
            float age = Schedule.AgeDays(epochTick, from) + (from <= AgeOffsetSinceTick ? AgeOffsetTicks / (float)Schedule.TicksPerDay : 0f);
            bool ancient = false;
            if (withMap)
            {
                if (owner == Owner.Faction) age += facts.SettlementDays();
                else if (owner == Owner.Ruin) ancient = true;
            }
            Amounts answer = AmountModel.Compute(new AmountInput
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
            }, tuning);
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

        internal static AmountInput InputFor(Building building, Place place, MapFacts facts, int epochTick, int notBefore = -1)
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
            if (notBefore >= 0 && (ancient || start > 0f || spawned < notBefore))
            {
                ancient = false;
                start = 0f;
                age = Schedule.AgeDays(epochTick, notBefore);
            }
            MaterialFactors made = MaterialOf(building);
            int landed = MapFacts.GrowthTick(building);
            bool shipped = landed != ShipLedger.None;
            float landedDays = 0f;
            if (shipped)
                landedDays = Schedule.AgeDays(epochTick, landed)
                    + (building.thingIDNumber <= AgeOffsetMaxId && landed < AgeOffsetSinceTick ? AgeOffsetTicks / (float)Schedule.TicksPerDay : 0f);
            return new AmountInput
            {
                ageDays = age,
                ancient = ancient,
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
