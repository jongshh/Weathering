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
        internal readonly float dryness;
        internal readonly float heat;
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

        private MapFacts(Map map, float wetness, float warmth, float dryness, float heat, bool airless, bool underground)
        {
            this.airless = airless;
            this.underground = underground;
            this.map = map;
            this.wetness = wetness;
            this.warmth = warmth;
            this.dryness = dryness;
            this.heat = heat;
            generationTick = map.generationTick;
            settlementUnit = Hash.Unit(map.uniqueID, 951);
        }

        internal static MapFacts Read(Map map)
        {
            float wetness = 0.5f, warmth = 1f, dryness = 0f, heat = 0f;
            bool airless = false, underground = false;
            try
            {
                MapGeneratorDef made = map.generatorDef;
                underground = made != null && made.isUnderground;
                Tile tile = map.TileInfo;
                if (tile != null)
                {
                    BiomeDef biome = map.Biome;
                    airless = biome != null && biome.inVacuum;
                    Climate.Read(tile.rainfall, tile.swampiness, tile.temperature, airless,
                        out wetness, out warmth, out dryness, out heat);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Reading the climate of a map failed: " + e, 0x57580004);
            }
            return new MapFacts(map, wetness, warmth, dryness, heat, airless, underground);
        }

        internal static Func<Building, int> RestoredTick;

        internal static Func<Map, int> GeneratedUpTo;

        internal static Func<Map, IntVec3, int> BridgeLaidTick;

        internal static Func<Building, int> ShipOrigin;

        internal static Func<Building, int> ShipLanded;

        internal static int GrowthTick(Building building)
        {
            Func<Building, int> landed = ShipLanded;
            int at = landed != null ? landed(building) : ShipLedger.None;
            if (at == ShipLedger.None) return ShipLedger.None;
            Func<Building, int> restored = RestoredTick;
            return restored != null ? CleanLedger.Later(at, restored(building)) : at;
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
            Func<Building, int> restored = RestoredTick;
            if (restored != null) tick = CleanLedger.Later(tick, restored(building));
            return tick;
        }

        internal bool PlacedWithMap(Building building, int spawnTick)
        {
            if (CameByShip(building)) return ShipLedger.IsAncient(spawnTick);
            if (spawnTick > generationTick + PlacedWithMapWindow) return false;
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
