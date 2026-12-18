using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Weathering.Core;
using Weathering.Render;
using Weathering.Sources;

namespace Weathering.Upkeep
{
    internal sealed class AutoOrders
    {
        internal Map map;
        private readonly List<Building> list = new List<Building>();
        private readonly Dictionary<int, int> placed = new Dictionary<int, int>();
        private readonly List<int> cells = new List<int>();
        private readonly Dictionary<int, int> cellPlaced = new Dictionary<int, int>();
        internal int mode = AutoRestore.Off, tuning = -1;
        internal float threshold = -1f;
        internal int check;
        internal bool adopted;

        private readonly Dictionary<int, int> setAside = new Dictionary<int, int>();
        private readonly HashSet<int> declined = new HashSet<int>();
        private readonly List<int> expired = new List<int>();
        private int pruneAt = 512;
        internal int failsInRow, pausedUntil;

        internal int SetAsideCount
        {
            get { return setAside.Count; }
        }

        internal int DeclinedCount
        {
            get { return declined.Count; }
        }

        internal void Decline(Thing thing)
        {
            if (thing != null) declined.Add(thing.thingIDNumber);
        }

        internal void DeclineCell(int index)
        {
            declined.Add(CellKey(index));
        }

        internal bool IsDeclined(Thing thing)
        {
            return thing != null && declined.Count > 0 && declined.Contains(thing.thingIDNumber);
        }

        internal bool IsDeclinedCell(int index)
        {
            return declined.Count > 0 && declined.Contains(CellKey(index));
        }

        internal void Forget(Thing thing)
        {
            if (thing != null && declined.Count > 0) declined.Remove(thing.thingIDNumber);
        }

        internal void ForgetCell(int index)
        {
            if (declined.Count > 0) declined.Remove(CellKey(index));
        }

        internal static int CellKey(int index)
        {
            return -1 - index;
        }

        internal bool Paused(int now)
        {
            return pausedUntil > now && pausedUntil - now <= AutoRule.AfterFailureTicks;
        }

        internal bool IsSetAside(Thing thing, int now)
        {
            return thing != null && IsSetAsideKey(thing.thingIDNumber, now);
        }

        internal bool IsSetAsideCell(int index, int now)
        {
            return IsSetAsideKey(CellKey(index), now);
        }

        private bool IsSetAsideKey(int key, int now)
        {
            if (setAside.Count == 0) return false;
            int until;
            if (!setAside.TryGetValue(key, out until)) return false;
            if (until > now && until - now <= AutoRule.AfterFailureTicks) return true;
            setAside.Remove(key);
            return false;
        }

        internal void SetAsideCell(int index, int now, int ticks)
        {
            SetAsideKey(CellKey(index), now, ticks);
        }

        internal void SetAside(Thing thing, int now, int ticks)
        {
            if (thing == null) return;
            SetAsideKey(thing.thingIDNumber, now, ticks);
        }

        private void SetAsideKey(int key, int now, int ticks)
        {
            if (setAside.Count >= pruneAt)
            {
                expired.Clear();
                foreach (KeyValuePair<int, int> pair in setAside)
                    if (pair.Value <= now || pair.Value - now > AutoRule.AfterFailureTicks) expired.Add(pair.Key);
                for (int i = 0; i < expired.Count; i++) setAside.Remove(expired[i]);
                expired.Clear();
                pruneAt = setAside.Count * 2 > 512 ? setAside.Count * 2 : 512;
            }
            setAside[key] = now + ticks;
        }

        internal int CellCount
        {
            get { return cells.Count; }
        }

        internal int CellAt(int at)
        {
            return cells[at];
        }

        internal bool HasCell(int index)
        {
            return cells.Count > 0 && cellPlaced.ContainsKey(index);
        }

        internal void AddCell(int index, int now)
        {
            if (cellPlaced.ContainsKey(index)) return;
            DesignationDef def = UpkeepDefs.AutoCellDesignation;
            if (def == null || map == null) return;
            IntVec3 cell = map.cellIndices.IndexToCell(index);
            if (map.designationManager.DesignationAt(cell, def) == null) map.designationManager.AddDesignation(new Designation(cell, def, null));
            cellPlaced[index] = now;
            cells.Add(index);
        }

        internal void RemoveCell(int index)
        {
            if (cells.Count == 0 || !cellPlaced.Remove(index)) return;
            cells.Remove(index);
            DesignationDef def = UpkeepDefs.AutoCellDesignation;
            if (def != null && map != null) map.designationManager.TryRemoveDesignation(map.cellIndices.IndexToCell(index), def);
        }

        internal bool MarkedCell(int index)
        {
            DesignationDef def = UpkeepDefs.AutoCellDesignation;
            return def != null && map != null && map.designationManager.DesignationAt(map.cellIndices.IndexToCell(index), def) != null;
        }

        internal int checkCell;

        internal int Count
        {
            get { return list.Count; }
        }

        internal Building At(int index)
        {
            return list[index];
        }

        internal bool Has(Thing thing)
        {
            return thing != null && list.Count > 0 && placed.ContainsKey(thing.thingIDNumber);
        }

        internal void Add(Building building, int now)
        {
            if (placed.ContainsKey(building.thingIDNumber)) return;
            DesignationDef def = UpkeepDefs.AutoDesignation;
            if (def == null || map == null || building.Map != map) return;
            if (map.designationManager.DesignationOn(building, def) == null) map.designationManager.AddDesignation(new Designation(building, def, null));
            placed[building.thingIDNumber] = now;
            list.Add(building);
        }

        internal void Remove(Thing thing)
        {
            if (thing == null || list.Count == 0 || !placed.Remove(thing.thingIDNumber)) return;
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] == thing)
                {
                    list.RemoveAt(i);
                    break;
                }
            DesignationDef def = UpkeepDefs.AutoDesignation;
            if (def != null && map != null) map.designationManager.TryRemoveDesignationOn(thing, def);
        }

        internal bool Marked(Thing thing)
        {
            DesignationDef def = UpkeepDefs.AutoDesignation;
            return def != null && map != null && map.designationManager.DesignationOn(thing, def) != null;
        }

        internal void Adopt(int now)
        {
            adopted = true;
            if (map == null || map.designationManager == null) return;
            DesignationDef def = UpkeepDefs.AutoDesignation;
            if (def != null)
                foreach (Designation designation in map.designationManager.designationsByDef[def])
                {
                    Building building = designation.target.Thing as Building;
                    if (building == null || !building.Spawned || building.Map != map || placed.ContainsKey(building.thingIDNumber)) continue;
                    placed[building.thingIDNumber] = now;
                    list.Add(building);
                }
            DesignationDef cellDef = UpkeepDefs.AutoCellDesignation;
            if (cellDef != null)
                foreach (Designation designation in map.designationManager.designationsByDef[cellDef])
                {
                    if (designation.target.HasThing || !designation.target.Cell.InBounds(map)) continue;
                    int index = map.cellIndices.CellToIndex(designation.target.Cell);
                    if (cellPlaced.ContainsKey(index)) continue;
                    cellPlaced[index] = now;
                    cells.Add(index);
                }
        }

        internal void Clear()
        {
            setAside.Clear();
            pruneAt = 512;
            failsInRow = 0;
            pausedUntil = 0;
            cells.Clear();
            cellPlaced.Clear();
            list.Clear();
            placed.Clear();
            TakeOff(UpkeepDefs.AutoDesignation);
            TakeOff(UpkeepDefs.AutoCellDesignation);
        }

        internal void ClearCells()
        {
            cells.Clear();
            cellPlaced.Clear();
            TakeOff(UpkeepDefs.AutoCellDesignation);
        }

        private void TakeOff(DesignationDef def)
        {
            if (def == null || map == null || map.designationManager == null) return;
            List<Designation> held = map.designationManager.designationsByDef[def];
            if (held != null && held.Count > 0) map.designationManager.RemoveAllDesignationsOfDef(def);
        }
    }

    internal static class AutoRestore
    {
        internal const int Off = 0, Home = 1, Zone = 2;

        internal static int Mode;
        internal static float Threshold = AutoRule.Default;

        private const double BudgetMs = 0.05;

        internal static long Looked, Ordered;

        internal static bool OnZone(RestoreZone zone, Building building)
        {
            if (zone == null || zone.Count == 0) return false;
            CellRect rect = building.OccupiedRect();
            for (int z = rect.minZ; z <= rect.maxZ; z++)
                for (int x = rect.minX; x <= rect.maxX; x++)
                    if (zone.Has(new IntVec3(x, 0, z))) return true;
            return false;
        }

        internal static bool BesideZone(RestoreZone zone, Building building)
        {
            if (zone == null || zone.Count == 0) return false;
            Weatherable.Kind kind = Weatherable.KindOf(building.def);
            if (kind != Weatherable.Kind.Wall && kind != Weatherable.Kind.Door) return false;
            CellRect rect = building.OccupiedRect();
            for (int x = rect.minX; x <= rect.maxX; x++)
                if (zone.Has(new IntVec3(x, 0, rect.minZ - 1)) || zone.Has(new IntVec3(x, 0, rect.maxZ + 1))) return true;
            for (int z = rect.minZ; z <= rect.maxZ; z++)
                if (zone.Has(new IntVec3(rect.minX - 1, 0, z)) || zone.Has(new IntVec3(rect.maxX + 1, 0, z))) return true;
            return false;
        }

        internal static bool InRange(int mode, Area home, RestoreZone zone, Building building)
        {
            if (mode != Zone) return home != null && home[building.Position];
            return OnZone(zone, building);
        }

        internal static bool InRangeCell(int mode, Area home, RestoreZone zone, IntVec3 cell)
        {
            if (mode != Zone) return home != null && home[cell];
            return zone != null && zone.Count > 0 && zone.Has(cell);
        }

        internal static bool WantedCell(Map map, RestoreZone zone, AutoOrders orders, IntVec3 cell)
        {
            int mode = Mode;
            if (mode == Off || !UpkeepSwitch.Enabled || orders == null || map == null || !cell.InBounds(map)) return false;
            if (!orders.HasCell(map.cellIndices.CellToIndex(cell)) || !MapComponent_WeatheringUpkeep.Restorable(map, cell)) return false;
            Area home = mode == Home && map.areaManager != null ? map.areaManager.Home : null;
            return InRangeCell(mode, home, zone, cell);
        }

        internal const int CellsPerFrame = 400;
        private const double CellBudgetMs = 0.03;

        internal static long OrderedCells;

        internal static void StepCells(Map map, RestoreZone zone, AutoOrders orders, ref int cursor, int now)
        {
            int mode = Mode;
            DesignationDef def = UpkeepDefs.BridgeDesignation;
            if (mode == Off || !UpkeepSwitch.Enabled || def == null || UpkeepDefs.AutoCellDesignation == null || UpkeepDefs.Job == null)
            {
                orders.ClearCells();
                return;
            }
            Area home = null;
            if (mode == Zone)
            {
                if (zone == null || zone.Count == 0)
                {
                    orders.ClearCells();
                    return;
                }
            }
            else
            {
                home = map.areaManager != null ? map.areaManager.Home : null;
                if (home == null || home.TrueCount == 0)
                {
                    orders.ClearCells();
                    return;
                }
            }
            CellIndices indices = map.cellIndices;
            DesignationManager designations = map.designationManager;
            int held = orders.CellCount;
            if (held > 0)
            {
                if (orders.checkCell >= held || orders.checkCell < 0) orders.checkCell = 0;
                int again = orders.CellAt(orders.checkCell);
                IntVec3 at = indices.IndexToCell(again);
                if (!InRangeCell(mode, home, zone, at) || !MapComponent_WeatheringUpkeep.Restorable(map, at) || designations.DesignationAt(at, def) != null)
                    orders.RemoveCell(again);
                else if (!orders.MarkedCell(again))
                {
                    orders.RemoveCell(again);
                    orders.DeclineCell(again);
                }
                else orders.checkCell++;
            }
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null) return;
            List<Designation> waiting = designations.designationsByDef[def];
            DesignationDef thingDef = UpkeepDefs.Designation;
            List<Designation> waitingThings = thingDef != null ? designations.designationsByDef[thingDef] : null;
            int room = AutoRule.MostWaiting - orders.Count - orders.CellCount - (waiting != null ? waiting.Count : 0) - (waitingThings != null ? waitingThings.Count : 0);
            if (room <= 0) return;
            int size = indices.NumGridCells;
            if (size <= 0) return;
            float threshold = Threshold;
            Meter.Begin(Meter.Auto);
            try
            {
                int look = size < CellsPerFrame ? size : CellsPerFrame;
                long began = Meter.Now();
                for (int i = 0; i < look; i++)
                {
                    if (cursor >= size || cursor < 0) cursor = 0;
                    int index = cursor++;
                    byte shown = driver.FloorShownAt(index);
                    if (shown < Channel.MinVisible) continue;
                    if (!AutoRule.Due(shown, threshold) || orders.HasCell(index) || orders.IsDeclinedCell(index) || orders.IsSetAsideCell(index, now)) continue;
                    IntVec3 cell = indices.IndexToCell(index);
                    if (!InRangeCell(mode, home, zone, cell) || cell.Fogged(map) || designations.DesignationAt(cell, def) != null) continue;
                    if (!MapComponent_WeatheringUpkeep.Restorable(map, cell)) continue;
                    orders.AddCell(index, now);
                    OrderedCells++;
                    if (--room <= 0) break;
                    if (Meter.Ms(Meter.Now() - began) >= CellBudgetMs) break;
                }
            }
            finally
            {
                Meter.End(Meter.Auto);
            }
        }

        internal static bool Wanted(Map map, RestoreZone zone, AutoOrders orders, Thing thing)
        {
            int mode = Mode;
            if (mode == Off || !UpkeepSwitch.Enabled || orders == null || !orders.Has(thing) || !thing.Spawned) return false;
            var building = thing as Building;
            if (building == null) return false;
            Area home = mode == Home && map.areaManager != null ? map.areaManager.Home : null;
            return InRange(mode, home, zone, building);
        }

        internal static void Step(Map map, RestoreZone zone, AutoOrders orders, ref int cursor, int now, Predicate<Building> includes = null)
        {
            int mode = Mode;
            DesignationDef def = UpkeepDefs.Designation;
            if (mode == Off || !UpkeepSwitch.Enabled || def == null || UpkeepDefs.AutoDesignation == null || UpkeepDefs.Job == null)
            {
                orders.Clear();
                return;
            }
            float threshold = Threshold;
            if (!orders.adopted)
            {
                orders.mode = mode;
                orders.threshold = threshold;
                orders.tuning = Tuning.Version;
                orders.Adopt(now);
            }
            else if (orders.mode != mode || orders.threshold != threshold || orders.tuning != Tuning.Version)
            {
                orders.Clear();
                orders.mode = mode;
                orders.threshold = threshold;
                orders.tuning = Tuning.Version;
            }
            Area home = null;
            if (mode == Zone)
            {
                if (zone == null || zone.Count == 0)
                {
                    orders.Clear();
                    return;
                }
            }
            else
            {
                home = map.areaManager != null ? map.areaManager.Home : null;
                if (home == null || home.TrueCount == 0)
                {
                    orders.Clear();
                    return;
                }
            }
            if (includes != null && orders.Count > 0)
            {
                Meter.Begin(Meter.Auto);
                try
                {
                    for (int i = orders.Count - 1; i >= 0; i--)
                    {
                        Building kept = orders.At(i);
                        if (kept != null && (!kept.Spawned || !includes(kept))) orders.Remove(kept);
                    }
                }
                finally
                {
                    Meter.End(Meter.Auto);
                }
            }
            DesignationManager designations = map.designationManager;
            int held = orders.Count;
            if (held > 0)
            {
                if (orders.check >= held || orders.check < 0) orders.check = 0;
                Building again = orders.At(orders.check);
                if (again == null || !again.Spawned || !InRange(mode, home, zone, again) || designations.DesignationOn(again, def) != null)
                    orders.Remove(again);
                else if (!orders.Marked(again))
                {
                    orders.Remove(again);
                    orders.Decline(again);
                }
                else orders.check++;
            }
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            int count = buildings.Count;
            if (count == 0) return;
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null) return;
            List<Designation> waiting = designations.designationsByDef[def];
            int room = AutoRule.MostWaiting - orders.Count - (waiting != null ? waiting.Count : 0);
            if (room <= 0) return;

            Meter.Begin(Meter.Auto);
            try
            {
                Faction player = Faction.OfPlayer;
                int look = count < AutoRule.PerFrame ? count : AutoRule.PerFrame;
                long began = Meter.Now();
                for (int i = 0; i < look; i++)
                {
                    if (cursor >= count || cursor < 0) cursor = 0;
                    Building building = buildings[cursor++];
                    Looked++;
                    if (building == null || !building.Spawned) continue;
                    IntVec3 at = building.Position;
                    if (!InRange(mode, home, zone, building) || orders.IsDeclined(building) || orders.IsSetAside(building, now)) continue;
                    if (includes != null && !includes(building)) continue;
                    bool due = AutoRule.Due(driver.ShownOf(building.thingIDNumber), threshold);
                    if (due && !orders.Has(building) && !at.Fogged(map) && !building.IsForbidden(player) && designations.DesignationOn(building, def) == null)
                    {
                        orders.Add(building, now);
                        Ordered++;
                        if (--room <= 0) break;
                    }
                    if (Meter.Ms(Meter.Now() - began) >= BudgetMs) break;
                }
            }
            finally
            {
                Meter.End(Meter.Auto);
            }
        }
    }
}
