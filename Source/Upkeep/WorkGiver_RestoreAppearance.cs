using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Weathering.Core;

namespace Weathering.Upkeep
{
    internal sealed class WorkGiver_RestoreAppearance : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode
        {
            get { return PathEndMode.Touch; }
        }

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            if (!UpkeepSwitch.Enabled || UpkeepDefs.Job == null) return true;
            DesignationManager designations = pawn.Map.designationManager;
            DesignationDef def = UpkeepDefs.Designation, bridge = UpkeepDefs.BridgeDesignation;
            if (def != null && designations.AnySpawnedDesignationOfDef(def)) return false;
            MapComponent_WeatheringUpkeep record = MapComponent_WeatheringUpkeep.For(pawn.Map);
            if (record != null && (record.Auto.Count > 0 || record.Auto.CellCount > 0)) return false;
            return bridge == null || !designations.AnySpawnedDesignationOfDef(bridge);
        }

        public override IEnumerable<IntVec3> PotentialWorkCellsGlobal(Pawn pawn)
        {
            DesignationDef def = UpkeepDefs.BridgeDesignation;
            if (def == null) yield break;
            foreach (Designation designation in pawn.Map.designationManager.SpawnedDesignationsOfDef(def))
                yield return designation.target.Cell;
            MapComponent_WeatheringUpkeep record = MapComponent_WeatheringUpkeep.For(pawn.Map);
            if (record == null) yield break;
            AutoOrders orders = record.Auto;
            if (orders.CellCount == 0) yield break;
            int now = Find.TickManager.TicksGame;
            if (orders.pausedUntil > now && orders.pausedUntil - now <= AutoRule.AfterFailureTicks) yield break;
            Danger danger = MaxPathDanger(pawn);
            CellIndices indices = pawn.Map.cellIndices;
            for (int i = 0; i < orders.CellCount; i++)
            {
                int index = orders.CellAt(i);
                IntVec3 cell = indices.IndexToCell(index);
                if (cell.IsForbidden(pawn) || !pawn.CanReach(cell, PathEndMode.Touch, danger))
                {
                    orders.PassedCell(index, now);
                    continue;
                }
                orders.TakeableCell(index);
                yield return cell;
            }
        }

        public override bool HasJobOnCell(Pawn pawn, IntVec3 c, bool forced = false)
        {
            DesignationDef def = UpkeepDefs.BridgeDesignation;
            if (def == null) return false;
            if (pawn.Map.designationManager.DesignationAt(c, def) == null)
            {
                if (!MapComponent_WeatheringUpkeep.AutoWantedCell(pawn.Map, c)) return false;
                if (!forced && MapComponent_WeatheringUpkeep.SetAsideCell(pawn.Map, c)) return false;
            }
            if (c.IsForbidden(pawn)) return false;
            if (!pawn.CanReach(c, PathEndMode.Touch, forced ? Danger.Deadly : MaxPathDanger(pawn))) return false;
            return !JobDriver_RestoreAppearance.TakenByAnother(pawn.Map, c, pawn);
        }

        public override Job JobOnCell(Pawn pawn, IntVec3 cell, bool forced = false)
        {
            JobDef job = UpkeepDefs.Job;
            return job != null ? JobMaker.MakeJob(job, cell) : null;
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            DesignationDef def = UpkeepDefs.Designation;
            if (def == null) yield break;
            foreach (Designation designation in pawn.Map.designationManager.SpawnedDesignationsOfDef(def))
                yield return designation.target.Thing;
            MapComponent_WeatheringUpkeep record = MapComponent_WeatheringUpkeep.For(pawn.Map);
            if (record == null) yield break;
            AutoOrders orders = record.Auto;
            int now = Find.TickManager.TicksGame;
            if (orders.pausedUntil > now && orders.pausedUntil - now <= AutoRule.AfterFailureTicks) yield break;
            Danger danger = MaxPathDanger(pawn);
            for (int i = 0; i < orders.Count; i++)
            {
                Building building = orders.At(i);
                if (building == null || !building.Spawned) continue;
                if (building.IsForbidden(pawn) || !pawn.CanReach(building, PathEndMode.Touch, danger))
                {
                    orders.Passed(building, now);
                    continue;
                }
                orders.Takeable(building);
                yield return building;
            }
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            DesignationDef def = UpkeepDefs.Designation;
            if (def == null || t == null || !t.Spawned) return false;
            if (pawn.Map.designationManager.DesignationOn(t, def) == null && !MapComponent_WeatheringUpkeep.AutoWanted(t)) return false;
            if (t.IsForbidden(pawn)) return false;
            if (!forced && MapComponent_WeatheringUpkeep.SetAside(t)) return false;
            return !JobDriver_RestoreAppearance.TakenByAnother(t, pawn);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            JobDef job = UpkeepDefs.Job;
            return job != null ? JobMaker.MakeJob(job, t) : null;
        }
    }
}
