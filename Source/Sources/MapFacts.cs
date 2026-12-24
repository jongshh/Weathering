using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Weathering.Core;

namespace Weathering.Sources
{
    internal sealed class MapFacts
    {
        internal const int PlacedWithMapWindow = 600;

        internal readonly Map map;
        internal readonly float wetness;
        internal readonly float warmth;
        internal readonly float yearWarmth;
        internal readonly float dryness;
        internal readonly float heat;
        internal readonly bool sandless;
        internal readonly float dryGround;
        internal readonly float winter;
        internal float chill;
        internal float seasonTemperature;
        internal readonly bool airless;
        internal readonly bool underground;
        internal readonly int generationTick;
        private int generatedUpTo = -1;
        internal readonly float settlementUnit;

        internal float SettlementDays()
        {
            return AmountModel.SettlementDays(settlementUnit, Tuning.Current);
        }

        private CreationIndex creation;

        private static readonly float[] months = new float[Climate.Months];

        private MapFacts(Map map, float wetness, float warmth, float yearWarmth, float dryness, float heat, bool sandless, float dryGround, float winter, bool airless, bool underground)
        {
            this.dryGround = dryGround;
            this.winter = winter;
            this.sandless = sandless;
            this.airless = airless;
            this.underground = underground;
            this.map = map;
            this.wetness = wetness;
            this.warmth = warmth;
            this.yearWarmth = yearWarmth;
            this.dryness = dryness;
            this.heat = heat;
            generationTick = map.generationTick;
            settlementUnit = Hash.Unit(map.uniqueID, 951);
        }

        internal static MapFacts Read(Map map)
        {
            int period = Schedule.PeriodTicks(Tuning.Current.updateDays);
            TickManager ticks = Find.TickManager;
            return Read(map, Schedule.EpochTick(Schedule.Epoch(ticks != null ? ticks.TicksGame : 0, period), period), period);
        }

        internal static MapFacts Read(Map map, int epochTick, int periodTicks)
        {
            float wetness = 0.5f, warmth = 1f, yearWarmth = 1f, dryness = 0f, heat = 0f, dryGround = 0f, winter = 0f;
            float chill = 0f, season = 21f;
            Tile tile = null;
            bool airless = false, underground = false, sandless = false;
            try
            {
                MapGeneratorDef made = map.generatorDef;
                underground = made != null && made.isUnderground;
                bool pocket = map.IsPocketMap;
                if (pocket)
                {
                    PocketClimate pocketClimate;
                    float above, aboveDry;
                    WetnessAbove(map, out above, out aboveDry);
                    if (ReadPocket(made, map.Biome, above, out pocketClimate))
                    {
                        airless = pocketClimate.airless;
                        wetness = pocketClimate.wetness;
                        warmth = pocketClimate.warmth;
                        yearWarmth = pocketClimate.yearWarmth;
                        dryness = pocketClimate.dryness;
                        heat = pocketClimate.heat;
                        winter = pocketClimate.winter;
                        chill = pocketClimate.chill;
                        season = pocketClimate.season;
                    }
                    else wetness = Climate.PocketWet(above);
                    if (!airless) dryGround = aboveDry;
                }
                tile = pocket ? null : map.TileInfo;
                if (tile != null)
                {
                    BiomeDef biome = map.Biome;
                    airless = biome != null && biome.inVacuum;
                    float[] year = airless ? null : Months(map, tile.temperature);
                    Climate.Read(tile.rainfall, tile.swampiness, tile.temperature, year, airless, out wetness, out warmth, out dryness, out heat);
                    winter = airless ? 0f : 1f - Climate.WinterShare(year);
                    yearWarmth = airless ? 0f : Climate.Warmth(tile.temperature);
                    if (!airless)
                    {
                        TickManager ticks = Find.TickManager;
                        long first = ((ticks != null ? (long)ticks.gameStartAbsTick : 0L) + epochTick) / Schedule.TicksPerDay;
                        season = Climate.SpanAverage(year, tile.temperature, first, periodTicks / (float)Schedule.TicksPerDay);
                        chill = Climate.Chill(season);
                    }
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Reading the climate of a map failed: " + e, 0x57580004);
            }
            try
            {
                sandless = !BiomeFacts.SandAbout(map);
                if (tile != null && !airless && !map.IsPocketMap && BiomeFacts.Sandy(map.Biome))
                    dryGround = wetness - Climate.GroundWetness(tile.rainfall, tile.swampiness, true);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Reading whether there is sand about a map failed: " + e, 0x57580085);
            }
            var facts = new MapFacts(map, wetness, warmth, yearWarmth, dryness, heat, sandless, dryGround, winter, airless, underground);
            facts.chill = chill;
            facts.seasonTemperature = season;
            try
            {
                Func<float> degree = StartDegree;
                if (degree != null) facts.startDegree = degree();
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Reading what the scenario says of the starting weathering failed: " + e, 0x57580088);
            }
            return facts;
        }

        internal static void WetnessAbove(Map map, out float wetness, out float dryGround)
        {
            wetness = -1f;
            dryGround = 0f;
            Map above = map;
            for (int deep = 0; deep < 4 && above != null && above.IsPocketMap; deep++)
            {
                PocketMapParent parent = above.PocketMapParent;
                above = parent != null ? parent.sourceMap : null;
            }
            if (above == null || above.IsPocketMap) return;
            BiomeDef biome = above.Biome;
            if (biome != null && biome.inVacuum)
            {
                wetness = 0f;
                return;
            }
            Tile tile = above.TileInfo;
            if (tile == null) return;
            wetness = Climate.Wetness(tile.rainfall, tile.swampiness);
            if (BiomeFacts.Sandy(biome)) dryGround = wetness - Climate.GroundWetness(tile.rainfall, tile.swampiness, true);
        }

        internal struct PocketClimate
        {
            public bool airless;
            public float temperature, wetness, warmth, yearWarmth, dryness, heat, winter, chill, season;
        }

        internal static bool ReadPocket(MapGeneratorDef made, BiomeDef biome, float above, out PocketClimate climate)
        {
            climate = default(PocketClimate);
            if (biome != null && biome.inVacuum)
            {
                climate.airless = true;
                return true;
            }
            PocketMapProperties pocket = made != null ? made.pocketMapProperties : null;
            if (pocket == null || float.IsNaN(pocket.temperature)) return false;
            float t = pocket.temperature;
            climate.temperature = t;
            Climate.Pocket(t, above, out climate.wetness, out climate.warmth, out climate.dryness, out climate.heat, out climate.winter);
            climate.yearWarmth = Climate.Warmth(t);
            climate.chill = Climate.Chill(t);
            climate.season = t;
            return true;
        }

        private static float[] Months(Map map, float average)
        {
            try
            {
                PlanetTile at = map.Tile;
                for (int i = 0; i < Climate.Months; i++)
                    months[i] = average + GenTemperature.OffsetFromSeasonCycle((5 * i + 2) * Schedule.TicksPerDay, at);
                return months;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Reading the months of a map's climate failed: " + e, 0x57580082);
                return null;
            }
        }

        internal static Func<Building, int> RestoredTick;

        internal const int NotKept = int.MinValue;
        internal static Func<Building, int> IvyRestoredTick;

        internal static bool ForIvy;

        internal static bool IvyKept(Building building)
        {
            Func<Building, int> kept = IvyRestoredTick;
            return kept != null && kept(building) != NotKept;
        }

        private static int RestoredAt(Building building)
        {
            if (ForIvy)
            {
                Func<Building, int> kept = IvyRestoredTick;
                int at = kept != null ? kept(building) : NotKept;
                if (at != NotKept) return at;
            }
            Func<Building, int> restored = RestoredTick;
            return restored != null ? restored(building) : -1;
        }

        internal static Func<Map, int> GeneratedUpTo;

        internal static Func<Map, IntVec3, PlacePast> PastAt;

        internal static Func<Map, IntVec3, int> BridgeLaidTick;

        internal static Func<Map, IntVec3, int> FloorLaidTick;

        internal static Func<Building, int> ShipOrigin;

        internal static Func<Building, int> ShipLanded;

        internal static int GrowthTick(Building building)
        {
            Func<Building, int> landed = ShipLanded;
            int at = landed != null ? landed(building) : ShipLedger.None;
            if (at == ShipLedger.None) return ShipLedger.None;
            return CleanLedger.Later(at, RestoredAt(building));
        }

        internal static bool CameByShip(Building building)
        {
            Func<Building, int> origin = ShipOrigin;
            if (origin != null && origin(building) != ShipLedger.None) return true;
            return building.spawnedTick < 0 && building.TickDeSpawned > 0;
        }

        internal int KnownOrEstimatedTick(Building building)
        {
            int tick = building.spawnedTick;
            if (tick >= 0) return tick;
            if (creation == null) creation = BuildCreationIndex();
            return creation.Estimate(building.thingIDNumber);
        }

        internal int SpawnTick(Building building)
        {
            int tick;
            Func<Building, int> origin = ShipOrigin;
            int before = origin != null ? origin(building) : ShipLedger.None;
            if (before != ShipLedger.None)
            {
                tick = before;
            }
            else
            {
                tick = building.spawnedTick;
                if (tick < 0)
                {
                    int left = building.TickDeSpawned;
                    if (left > 0)
                    {
                        tick = left;
                    }
                    else
                    {
                        if (creation == null) creation = BuildCreationIndex();
                        tick = creation.Estimate(building.thingIDNumber);
                    }
                }
            }
            return CleanLedger.Later(tick, RestoredAt(building));
        }

        internal bool LooseWithMap(Thing thing, int tick)
        {
            if (generatedUpTo < 0)
            {
                Func<Map, int> noted = GeneratedUpTo;
                if (noted != null) generatedUpTo = noted(map);
            }
            return AgeRule.LooseWithMap(tick, generationTick, thing.thingIDNumber, generatedUpTo);
        }

        internal static Func<float> StartDegree;
        private float startDegree = -1f;

        internal static Func<Building, int> OwnedAtStart;

        internal bool Aged(Building building, ref int tick, out float start)
        {
            start = 0f;
            if (!PlacedWithMap(building, tick)) return false;
            float share = AgeRule.StartShare(Tuning.Current.freshStart, startDegree);
            if (share >= 1f) return true;
            bool shipped = CameByShip(building);
            if (!AgeRule.FreshStart(true, PlayersFromStart(building), true, shipped, generationTick, PlacedWithMapWindow)) return true;
            tick = AgeRule.FreshTick(shipped, generationTick);
            start = share;
            return false;
        }

        internal static bool PlayersFromStart(Building building)
        {
            Faction owner = building.Faction;
            if (owner == null || !owner.IsPlayer) return false;
            Func<Building, int> noted = OwnedAtStart;
            return AgeRule.OwnedAtStart(noted != null ? noted(building) : -1, true);
        }

        internal bool PlacedWithMap(Building building, int spawnTick)
        {
            if (CameByShip(building)) return ShipLedger.IsAncient(spawnTick);
            if (spawnTick > generationTick + PlacedWithMapWindow) return false;
            if (CleanLedger.CountsFromRestore(spawnTick, RestoredAt(building))) return false;
            if (generatedUpTo < 0)
            {
                Func<Map, int> noted = GeneratedUpTo;
                if (noted != null) generatedUpTo = noted(map);
            }
            Faction owner = building.Faction;
            return AgeRule.WithMap(spawnTick, generationTick, building.thingIDNumber, generatedUpTo, owner != null && owner.IsPlayer, PlacedWithMapWindow);
        }

        private CreationIndex BuildCreationIndex()
        {
            List<Thing> things = map.listerThings.AllThings;
            var ids = new int[things.Count];
            var ticks = new int[things.Count];
            int count = 0, lowId = int.MaxValue, highId = int.MinValue;
            for (int i = 0; i < things.Count; i++)
            {
                Thing thing = things[i];
                int id = thing.thingIDNumber;
                if (id < lowId) lowId = id;
                if (id > highId) highId = id;
                if (thing.spawnedTick < 0 || !(thing is Building)) continue;
                ids[count] = id;
                ticks[count] = thing.spawnedTick;
                count++;
            }
            if (things.Count == 0) lowId = highId = 0;
            TickManager manager = Find.TickManager;
            int now = manager != null ? manager.TicksGame : generationTick;
            return new CreationIndex(ids, ticks, count, lowId, generationTick, highId + 1, now);
        }
    }

    internal static class BuildingState
    {
        internal static float Health(Building building)
        {
            int max = building.MaxHitPoints;
            return max > 0 ? building.HitPoints / (float)max : 1f;
        }

        internal static bool Burning(Building building)
        {
            Map map = building.Map;
            if (map == null) return false;
            List<Thing> things = map.thingGrid.ThingsListAtFast(building.Position);
            for (int i = 0; i < things.Count; i++)
                if (things[i] is Fire) return true;
            return false;
        }

        internal static MaterialKind KindOf(ThingDef material, float rustiness)
        {
            bool metallic = false, woody = false, stony = false, fabric = false, leathery = false;
            StuffProperties props = material != null ? material.stuffProps : null;
            List<StuffCategoryDef> categories = props != null ? props.categories : null;
            if (categories != null)
            {
                for (int i = 0; i < categories.Count; i++)
                {
                    StuffCategoryDef category = categories[i];
                    if (category == StuffCategoryDefOf.Metallic) metallic = true;
                    else if (category == StuffCategoryDefOf.Woody) woody = true;
                    else if (category == StuffCategoryDefOf.Stony) stony = true;
                    else if (category == StuffCategoryDefOf.Fabric) fabric = true;
                    else if (category == StuffCategoryDefOf.Leathery) leathery = true;
                }
            }
            return MaterialRule.Kind(metallic, woody, stony, fabric, leathery, rustiness);
        }

        internal static float RustFactor(ThingDef material)
        {
            return material == ThingDefOf.Steel ? 1f : 0f;
        }
    }
}
