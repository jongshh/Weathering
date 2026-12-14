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
        private readonly List<Building> list = new List<Building>();
        private readonly HashSet<int> ids = new HashSet<int>();
        private readonly List<int> cells = new List<int>();
        private readonly HashSet<int> cellSet = new HashSet<int>();
        private readonly List<int> givenUpCells = new List<int>();
        internal int mode = AutoRestore.Off, tuning = -1;
        internal float threshold = -1f;
        internal int check;

        private struct Passes
        {
            internal int count, last;
        }

        private readonly Dictionary<int, Passes> passed = new Dictionary<int, Passes>();
        private readonly Dictionary<int, int> setAside = new Dictionary<int, int>();
        private readonly List<Building> givenUp = new List<Building>();
        private readonly List<int> expired = new List<int>();
        private int pruneAt = 512;
        internal int failsInRow, pausedUntil;

        internal int SetAsideCount
        {
            get { return setAside.Count; }
        }

        internal static int CellKey(int index)
        {
            return -1 - index;
        }

        internal void Passed(Building building, int now)
        {
            if (PassedKey(building.thingIDNumber, now)) givenUp.Add(building);
        }

        internal void PassedCell(int index, int now)
        {
            if (PassedKey(CellKey(index), now)) givenUpCells.Add(index);
        }

        private bool PassedKey(int key, int now)
        {
            Passes passes;
            passed.TryGetValue(key, out passes);
            bool before = passes.count >= AutoRule.MostPasses;
            bool over = AutoRule.PassedOver(ref passes.count, ref passes.last, now);
            passed[key] = passes;
            return over && !before;
        }

        internal void Takeable(Building building)
        {
            if (passed.Count > 0) passed.Remove(building.thingIDNumber);
        }

        internal void TakeableCell(int index)
        {
            if (passed.Count > 0) passed.Remove(CellKey(index));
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
            if (until > now && until - now <= AutoRule.SetAsideTicks) return true;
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
                    if (pair.Value <= now || pair.Value - now > AutoRule.SetAsideTicks) expired.Add(pair.Key);
                for (int i = 0; i < expired.Count; i++) setAside.Remove(expired[i]);
                expired.Clear();
                pruneAt = setAside.Count * 2 > 512 ? setAside.Count * 2 : 512;
            }
            setAside[key] = now + ticks;
        }

        internal void DropGivenUp(int now)
        {
            if (givenUp.Count == 0) return;
            for (int i = 0; i < givenUp.Count; i++)
            {
                Building building = givenUp[i];
                Passes passes;
                if (building == null || !passed.TryGetValue(building.thingIDNumber, out passes) || passes.count < AutoRule.MostPasses) continue;
                Remove(building);
                SetAside(building, now, AutoRule.SetAsideTicks);
            }
            givenUp.Clear();
            for (int i = 0; i < givenUpCells.Count; i++)
            {
                int index = givenUpCells[i];
                Passes passes;
                if (!passed.TryGetValue(CellKey(index), out passes) || passes.count < AutoRule.MostPasses) continue;
                RemoveCell(index);
                SetAsideCell(index, now, AutoRule.SetAsideTicks);
            }
            givenUpCells.Clear();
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
            return cells.Count > 0 && cellSet.Contains(index);
        }

        internal void AddCell(int index)
        {
            if (cellSet.Add(index)) cells.Add(index);
        }

        internal void RemoveCell(int index)
        {
            if (cells.Count == 0 || !cellSet.Remove(index)) return;
            passed.Remove(CellKey(index));
            cells.Remove(index);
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
            return thing != null && list.Count > 0 && ids.Contains(thing.thingIDNumber);
        }

        internal void Add(Building building)
        {
            if (ids.Add(building.thingIDNumber)) list.Add(building);
        }

        internal void Remove(Thing thing)
        {
            if (thing == null || list.Count == 0 || !ids.Remove(thing.thingIDNumber)) return;
            passed.Remove(thing.thingIDNumber);
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] == thing)
                {
                    list.RemoveAt(i);
                    break;
                }
        }

        internal void Clear()
        {
            passed.Clear();
            setAside.Clear();
            pruneAt = 512;
            givenUp.Clear();
            givenUpCells.Clear();
            failsInRow = 0;
            pausedUntil = 0;
            cells.Clear();
            cellSet.Clear();
            if (list.Count == 0) return;
            list.Clear();
            ids.Clear();
        }
    }

    internal static class AutoRestore
    {
        internal const int Off = 0, Home = 1, Zone = 2;

        internal static int Mode;
        internal static float Threshold = AutoRule.Default;

        internal static Func<Building, Amounts> AmountOf;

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
            if (mode == Off || !UpkeepSwitch.Enabled || def == null || UpkeepDefs.Job == null)
            {
                if (orders.CellCount > 0) ClearCells(orders);
                return;
            }
            Area home = null;
            if (mode == Zone)
            {
                if (zone == null || zone.Count == 0)
                {
                    ClearCells(orders);
                    return;
                }
            }
            else
            {
                home = map.areaManager != null ? map.areaManager.Home : null;
                if (home == null || home.TrueCount == 0)
                {
                    ClearCells(orders);
                    return;
                }
            }
            CellIndices indices = map.cellIndices;
            int held = orders.CellCount;
            if (held > 0)
            {
                if (orders.checkCell >= held || orders.checkCell < 0) orders.checkCell = 0;
                int again = orders.CellAt(orders.checkCell);
                IntVec3 at = indices.IndexToCell(again);
                if (!InRangeCell(mode, home, zone, at) || !MapComponent_WeatheringUpkeep.Restorable(map, at)) orders.RemoveCell(again);
                else orders.checkCell++;
            }
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null) return;
            DesignationManager designations = map.designationManager;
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
                var amounts = new Amounts();
                for (int i = 0; i < look; i++)
                {
                    if (cursor >= size || cursor < 0) cursor = 0;
                    int index = cursor++;
                    byte shown = driver.FloorShownAt(index);
                    if (shown < Channel.MinVisible) continue;
                    amounts.moss = shown;
                    if (!AutoRule.Due(amounts, threshold) || orders.HasCell(index) || orders.IsSetAsideCell(index, now)) continue;
                    IntVec3 cell = indices.IndexToCell(index);
                    if (!InRangeCell(mode, home, zone, cell) || cell.Fogged(map) || designations.DesignationAt(cell, def) != null) continue;
                    if (!MapComponent_WeatheringUpkeep.Restorable(map, cell)) continue;
                    orders.AddCell(index);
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

        private static void ClearCells(AutoOrders orders)
        {
            for (int i = orders.CellCount - 1; i >= 0; i--) orders.RemoveCell(orders.CellAt(i));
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
            Func<Building, Amounts> amountOf = AmountOf;
            DesignationDef def = UpkeepDefs.Designation;
            if (mode == Off || !UpkeepSwitch.Enabled || amountOf == null || def == null || UpkeepDefs.Job == null)
            {
                orders.Clear();
                return;
            }
            float threshold = Threshold;
            if (orders.mode != mode || orders.threshold != threshold || orders.tuning != Tuning.Version)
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
            orders.DropGivenUp(now);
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
            int held = orders.Count;
            if (held > 0)
            {
                if (orders.check >= held || orders.check < 0) orders.check = 0;
                Building again = orders.At(orders.check);
                if (again == null || !again.Spawned || !InRange(mode, home, zone, again)) orders.Remove(again);
                else orders.check++;
            }
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            int count = buildings.Count;
            if (count == 0) return;
            DesignationManager designations = map.designationManager;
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
                    if (!InRange(mode, home, zone, building) || orders.IsSetAside(building, now)) continue;
                    if (includes != null && !includes(building)) continue;
                    bool due = AutoRule.Due(amountOf(building), threshold);
                    if (due && !orders.Has(building) && !at.Fogged(map) && !building.IsForbidden(player) && designations.DesignationOn(building, def) == null)
                    {
                        orders.Add(building);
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
