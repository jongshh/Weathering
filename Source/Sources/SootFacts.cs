using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Sources
{
    internal struct SootSource
    {
        public IntVec3 cell;
        public byte kind;
        public float reach;
        public int spawnTick;
        public int id;
        public bool withMap;
        public Room room;
    }

    internal static class SootFacts
    {
        internal const byte Hearth = 0, BurnedFloor = 1, Ash = 2, Fire = 3;

        private static readonly Dictionary<ThingDef, float> heat = new Dictionary<ThingDef, float>();
        private static HashSet<TerrainDef> burnedFloors;

        internal static float HearthHeat(ThingDef def)
        {
            if (def == null) return 0f;
            float value;
            if (heat.TryGetValue(def, out value)) return value;
            value = 0f;
            try
            {
                if (def.category == ThingCategory.Building && def.comps != null)
                {
                    bool overlay = false, fuelled = false, wood = false, power = false, cools = false;
                    float pushed = 0f;
                    for (int i = 0; i < def.comps.Count; i++)
                    {
                        CompProperties comp = def.comps[i];
                        if (comp.GetType() == typeof(CompProperties_FireOverlay)) overlay = true;
                        var pusher = comp as CompProperties_HeatPusher;
                        if (pusher != null && pusher.heatPerSecond > pushed) pushed = pusher.heatPerSecond;
                        if (pusher != null && pusher.heatPerSecond < 0f) cools = true;
                        var fuel = comp as CompProperties_Refuelable;
                        if (fuel != null && fuel.fuelFilter != null
                            && (fuel.fuelFilter.Allows(ThingDefOf.WoodLog) || fuel.fuelFilter.Allows(ThingDefOf.Chemfuel))) fuelled = true;
                        if (fuel != null && fuel.fuelFilter != null && fuel.fuelFilter.Allows(ThingDefOf.WoodLog)) wood = true;
                        var plant = comp as CompProperties_Power;
                        if (plant != null && plant.PowerConsumption < 0f) power = true;
                    }
                    if (overlay) value = pushed > 0f ? pushed : 3.5f;
                    else if (fuelled && pushed > 0f) value = pushed;
                    else if (fuelled && power) value = SootRule.BigHeat;
                    else if (wood && !cools) value = 3.5f;
                }
            }
            catch (Exception e)
            {
                value = 0f;
                Log.ErrorOnce("[Weathering] Reading whether " + def.defName + " burns something failed. It soots nothing: " + e,
                    unchecked((int)0x57580350 ^ def.defName.GetHashCode()));
            }
            heat[def] = value;
            return value;
        }

        internal static bool IsBurnedFloor(TerrainDef terrain)
        {
            if (terrain == null) return false;
            if (burnedFloors == null)
            {
                var found = new HashSet<TerrainDef>();
                List<TerrainDef> all = DefDatabase<TerrainDef>.AllDefsListForReading;
                for (int i = 0; i < all.Count; i++)
                    if (all[i].burnedDef != null) found.Add(all[i].burnedDef);
                burnedFloors = found;
            }
            return burnedFloors.Contains(terrain);
        }

        internal static void Collect(Map map, CellRect area, MapFacts facts, List<SootSource> into)
        {
            area = area.ClipInsideMap(map);
            TerrainGrid terrain = map.terrainGrid;
            ThingGrid things = map.thingGrid;
            foreach (IntVec3 cell in area)
            {
                if (IsBurnedFloor(terrain.TerrainAt(cell)))
                    into.Add(new SootSource { cell = cell, kind = BurnedFloor, room = cell.GetRoom(map) });
                List<Thing> here = things.ThingsListAtFast(cell);
                for (int i = 0; i < here.Count; i++)
                {
                    Thing thing = here[i];
                    ThingDef def = thing.def;
                    if (def == ThingDefOf.Fire)
                    {
                        into.Add(new SootSource { cell = cell, kind = Fire, room = cell.GetRoom(map) });
                    }
                    else if (def == ThingDefOf.Filth_Ash)
                    {
                        into.Add(new SootSource { cell = cell, kind = Ash, spawnTick = thing.spawnedTick, room = cell.GetRoom(map) });
                    }
                    else if (def.category == ThingCategory.Building && thing.Position == cell)
                    {
                        float pushed = HearthHeat(def);
                        if (pushed <= 0f) continue;
                        var building = thing as Building;
                        if (building == null) continue;
                        IntVec3 at = HearthCell(map, building);
                        int lit = facts.SpawnTick(building);
                        float began;
                        bool aged = facts.Aged(building, ref lit, out began);
                        into.Add(new SootSource
                        {
                            cell = at,
                            kind = Hearth,
                            reach = SootRule.Reach(pushed),
                            spawnTick = lit,
                            id = building.thingIDNumber,
                            withMap = aged,
                            room = at.InBounds(map) ? at.GetRoom(map) : null,
                        });
                    }
                }
            }
        }

        private static IntVec3 HearthCell(Map map, Building hearth)
        {
            IntVec3 cell = hearth.Position;
            Building on = map.edificeGrid[cell];
            if (on != null && on != hearth && on.def.Fillage == FillCategory.Full)
            {
                IntVec3 front = cell + hearth.Rotation.FacingCell;
                if (front.InBounds(map)) return front;
            }
            return cell;
        }

        internal static void At(List<SootSource> sources, Map map, IntVec3 cell, int surfaceSpawnTick, bool surfaceWithMap, int epochTick,
            float ageOffsetDays, int offsetMaxId, out float living, out float fire)
        {
            living = 0f;
            fire = 0f;
            if (sources == null || sources.Count == 0 || !cell.InBounds(map)) return;
            Room here = cell.GetRoom(map);
            for (int i = 0; i < sources.Count; i++)
            {
                SootSource source = sources[i];
                if (here != null && source.room != null && here != source.room) continue;
                float dx = source.cell.x - cell.x, dz = source.cell.z - cell.z;
                float distance = Mathf.Sqrt(dx * dx + dz * dz);
                if (distance > SootRule.MaxDistance) continue;
                float value;
                switch (source.kind)
                {
                    case Hearth:
                        float falloff = SootRule.Falloff(distance, source.reach);
                        if (falloff <= 0f) break;
                        int newer = Math.Max(source.spawnTick, surfaceSpawnTick);
                        float ageDays = source.withMap && surfaceWithMap ? 100000f
                            : Schedule.AgeDays(epochTick, newer) + (source.id <= offsetMaxId ? ageOffsetDays : 0f);
                        value = SootRule.Living(falloff, ageDays);
                        if (value > living) living = value;
                        break;
                    case BurnedFloor:
                        float stood = surfaceWithMap ? 100000f
                            : Schedule.AgeDays(epochTick, surfaceSpawnTick) + ageOffsetDays;
                        value = SootRule.Trace(SootRule.BurnedFloor * SootRule.Falloff(distance, SootRule.ReachBurnedFloor), stood);
                        if (value > fire) fire = value;
                        break;
                    case Ash:
                        if (!SootRule.AshCounts(source.spawnTick, surfaceSpawnTick)) break;
                        value = SootRule.Ash * SootRule.Falloff(distance, SootRule.ReachAsh);
                        if (value > fire) fire = value;
                        break;
                    default:
                        value = SootRule.Fire * SootRule.Falloff(distance, SootRule.ReachFire);
                        if (value > fire) fire = value;
                        break;
                }
            }
        }
    }
}
