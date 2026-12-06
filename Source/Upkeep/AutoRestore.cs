using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Weathering.Core;

namespace Weathering.Upkeep
{
    internal sealed class AutoOrders
    {
        private readonly List<Building> list = new List<Building>();
        private readonly HashSet<int> ids = new HashSet<int>();
        internal int mode = AutoRestore.Off, tuning = -1;
        internal float threshold = -1f;
        internal int check;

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
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] == thing)
                {
                    list.RemoveAt(i);
                    break;
                }
        }

        internal void Clear()
        {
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

        private static bool InRange(int mode, Area home, RestoreZone zone, IntVec3 at)
        {
            return mode == Zone ? zone != null && zone.Has(at) : home != null && home[at];
        }

        internal static bool Wanted(Map map, RestoreZone zone, AutoOrders orders, Thing thing)
        {
            int mode = Mode;
            if (mode == Off || !UpkeepSwitch.Enabled || orders == null || !orders.Has(thing) || !thing.Spawned) return false;
            Area home = mode == Home && map.areaManager != null ? map.areaManager.Home : null;
            return InRange(mode, home, zone, thing.Position);
        }

        internal static void Step(Map map, RestoreZone zone, AutoOrders orders, ref int cursor)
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
            int held = orders.Count;
            if (held > 0)
            {
                if (orders.check >= held || orders.check < 0) orders.check = 0;
                Building again = orders.At(orders.check);
                if (again == null || !again.Spawned || !InRange(mode, home, zone, again.Position)) orders.Remove(again);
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
                    if (home != null ? !home[at] : !zone.Has(at)) continue;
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
