using System.Collections.Generic;
using RimWorld;
using Verse;
using Weathering.Core;
using Weathering.Effects;
using Weathering.Model;
using Weathering.Render;
using Weathering.Sources;

namespace Weathering.DevMenu
{
    internal static class MenuEdits
    {
        private static readonly HashSet<int> seen = new HashSet<int>();

        internal static void Change(Map map, CellRect area, int channel, int step, string what)
        {
            if (map == null) return;
            area = area.ClipInsideMap(map);
            int things = 0, cells = 0;
            seen.Clear();
            CellRect reach = area;
            foreach (IntVec3 cell in area)
            {
                List<Thing> here = map.thingGrid.ThingsListAtFast(cell);
                for (int i = 0; i < here.Count; i++)
                {
                    var building = here[i] as Building;
                    if (building == null || !seen.Add(building.thingIDNumber)) continue;
                    if (Weatherable.KindOf(building.def) == Weatherable.Kind.None) continue;
                    EditRule.Take(Edits.ThingToChange(map, building.thingIDNumber), channel, step);
                    Edits.DoneThing(map, building.thingIDNumber);
                    reach = reach.Encapsulate(building.OccupiedRect());
                    things++;
                }
                if (!Counts(map, cell, false)) continue;
                EditRule.Take(Edits.CellToChange(map, cell), channel, step);
                Edits.DoneCell(map, cell);
                cells++;
            }
            Changed(map, reach);
            WeatheringDevMenu.Tell(what + ": " + things + " things, " + cells + " cells.");
        }

        internal static void Age(Map map, CellRect area, int ticks)
        {
            if (map == null) return;
            area = area.ClipInsideMap(map);
            int things = 0, cells = 0;
            seen.Clear();
            CellRect reach = area;
            foreach (IntVec3 cell in area)
            {
                List<Thing> here = map.thingGrid.ThingsListAtFast(cell);
                for (int i = 0; i < here.Count; i++)
                {
                    var building = here[i] as Building;
                    if (building == null || !seen.Add(building.thingIDNumber)) continue;
                    if (Weatherable.KindOf(building.def) == Weatherable.Kind.None) continue;
                    EditRule.TakeAge(Edits.ThingToChange(map, building.thingIDNumber), ticks, Find.TickManager.TicksGame);
                    Edits.DoneThing(map, building.thingIDNumber);
                    reach = reach.Encapsulate(building.OccupiedRect());
                    things++;
                }
                if (!Counts(map, cell, true)) continue;
                EditRule.TakeAge(Edits.CellToChange(map, cell), ticks, Find.TickManager.TicksGame);
                Edits.DoneCell(map, cell);
                cells++;
            }
            Changed(map, reach);
            float days = ticks / (float)Schedule.TicksPerDay;
            WeatheringDevMenu.Tell("Age " + (days > 0f ? "+" : "") + days.ToString("0.#") + " days: " + things + " things, " + cells + " cells.");
        }

        internal static int Undo(Map map)
        {
            if (map == null) return 0;
            int count = Edits.Clear(map);
            Changed(map, CellRect.WholeMap(map));
            return count;
        }

        internal static void Rebake(Map map)
        {
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null) return;
            driver.RebakeAll();
            driver.Realtime.WeighAgain();
            driver.Bones.WeighAgain();
            AmountTable.Clear();
        }

        private static bool Counts(Map map, IntVec3 cell, bool aged)
        {
            TerrainDef terrain = map.terrainGrid.TerrainAt(cell);
            TerrainDef foundation = map.terrainGrid.FoundationAt(cell);
            if ((terrain != null && terrain.bridge) || (foundation != null && foundation.bridge)) return true;
            if (!aged && terrain != null && terrain.IsFloor) return true;
            List<Thing> here = map.thingGrid.ThingsListAtFast(cell);
            for (int i = 0; i < here.Count; i++)
            {
                Thing thing = here[i];
                if (thing is Corpse || LooseFacts.ChunkOf(thing.def) != LooseFacts.Chunk.None) return true;
            }
            return false;
        }

        private static void Changed(Map map, CellRect area)
        {
            AmountTable.Clear();
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null) return;
            driver.Invalidate(area);
            driver.Realtime.WeighAgain();
            driver.Bones.WeighAgain();
        }
    }
}
