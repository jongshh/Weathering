using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Weathering.Core;
using Weathering.Sources;

namespace Weathering.Upkeep
{
    internal sealed class AutoOrders
    {
        private readonly List<Building> list = new List<Building>();
        private readonly HashSet<int> ids = new HashSet<int>();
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

        internal void Passed(Building building, int now)
        {
            int id = building.thingIDNumber;
            Passes passes;
            passed.TryGetValue(id, out passes);
            bool before = passes.count >= AutoRule.MostPasses;
            bool over = AutoRule.PassedOver(ref passes.count, ref passes.last, now);
            passed[id] = passes;
            if (over && !before) givenUp.Add(building);
        }

        internal void Takeable(Building building)
        {
            if (passed.Count > 0) passed.Remove(building.thingIDNumber);
        }

        internal bool IsSetAside(Thing thing, int now)
        {
            if (setAside.Count == 0 || thing == null) return false;
            int until;
            if (!setAside.TryGetValue(thing.thingIDNumber, out until)) return false;
            if (until > now && until - now <= AutoRule.SetAsideTicks) return true;
            setAside.Remove(thing.thingIDNumber);
            return false;
        }

        internal void SetAside(Thing thing, int now, int ticks)
        {
            if (thing == null) return;
            if (setAside.Count >= pruneAt)
            {
                expired.Clear();
                foreach (KeyValuePair<int, int> pair in setAside)
                    if (pair.Value <= now || pair.Value - now > AutoRule.SetAsideTicks) expired.Add(pair.Key);
                for (int i = 0; i < expired.Count; i++) setAside.Remove(expired[i]);
                expired.Clear();
                pruneAt = setAside.Count * 2 > 512 ? setAside.Count * 2 : 512;
            }
            setAside[thing.thingIDNumber] = now + ticks;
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
        }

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
            failsInRow = 0;
            pausedUntil = 0;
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
