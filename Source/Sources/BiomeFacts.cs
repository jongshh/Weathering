using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Weathering.Sources
{
    internal static class BiomeFacts
    {
        private static readonly Dictionary<BiomeDef, bool> sandy = new Dictionary<BiomeDef, bool>();
        private static readonly List<PlanetTile> near = new List<PlanetTile>();

        internal static bool Sandy(BiomeDef biome)
        {
            if (biome == null) return false;
            bool known;
            if (sandy.TryGetValue(biome, out known)) return known;
            known = false;
            if (biome.terrainsByFertility != null)
                for (int i = 0; i < biome.terrainsByFertility.Count && !known; i++)
                    known = IsSand(biome.terrainsByFertility[i] != null ? biome.terrainsByFertility[i].terrain : null);
            if (biome.terrainPatchMakers != null)
                for (int i = 0; i < biome.terrainPatchMakers.Count && !known; i++)
                {
                    TerrainPatchMaker maker = biome.terrainPatchMakers[i];
                    if (maker == null || maker.thresholds == null) continue;
                    for (int k = 0; k < maker.thresholds.Count && !known; k++)
                        known = IsSand(maker.thresholds[k] != null ? maker.thresholds[k].terrain : null);
                }
            if (biome.baseWeatherCommonalities != null)
                for (int i = 0; i < biome.baseWeatherCommonalities.Count && !known; i++)
                {
                    WeatherCommonalityRecord record = biome.baseWeatherCommonalities[i];
                    known = record != null && record.weather != null && record.commonality > 0f && record.weather.sandRate > 0f;
                }
            sandy[biome] = known;
            return known;
        }

        private static bool IsSand(TerrainDef terrain)
        {
            return terrain != null && terrain.categoryType == TerrainDef.TerrainCategoryType.Sand;
        }

        internal static bool SandAbout(Map map)
        {
            if (map == null || map.IsPocketMap) return false;
            if (Sandy(map.Biome)) return true;
            PlanetTile at = map.Tile;
            if (!at.Valid) return false;
            WorldGrid grid = Find.WorldGrid;
            near.Clear();
            grid.GetTileNeighbors(at, near);
            for (int i = 0; i < near.Count; i++)
            {
                Tile tile = grid[near[i]];
                if (tile != null && !tile.WaterCovered && Sandy(tile.PrimaryBiome)) return true;
            }
            return false;
        }
    }
}
