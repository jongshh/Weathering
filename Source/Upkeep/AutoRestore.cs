using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Weathering.Core;

namespace Weathering.Upkeep
{
    internal static class AutoRestore
    {
        internal const int Off = 0, Home = 1, Zone = 2;

        internal static int Mode;
        internal static float Threshold = AutoRule.Default;

        internal static Func<Building, Amounts> AmountOf;

        private const double BudgetMs = 0.05;

        internal static long Looked, Ordered;

        internal static void Step(Map map, RestoreZone zone, ref int cursor)
        {
            int mode = Mode;
            if (mode == Off || !UpkeepSwitch.Enabled) return;
            Func<Building, Amounts> amountOf = AmountOf;
            DesignationDef def = UpkeepDefs.Designation;
            if (amountOf == null || def == null || UpkeepDefs.Job == null) return;
            Area home = null;
            if (mode == Zone)
            {
                if (zone == null || zone.Count == 0) return;
            }
            else
            {
                home = map.areaManager != null ? map.areaManager.Home : null;
                if (home == null || home.TrueCount == 0) return;
            }
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            int count = buildings.Count;
            if (count == 0) return;
            DesignationManager designations = map.designationManager;
            List<Designation> waiting = designations.designationsByDef[def];
            int room = AutoRule.MostWaiting - (waiting != null ? waiting.Count : 0);
            if (room <= 0) return;

            Meter.Begin(Meter.Auto);
            try
            {
                float threshold = Threshold;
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
                    if (due && !at.Fogged(map) && !building.IsForbidden(player) && designations.DesignationOn(building, def) == null)
                    {
                        designations.AddDesignation(new Designation(building, def, null));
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
