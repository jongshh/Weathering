using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Weathering.Core;

namespace Weathering.Upkeep
{
    internal sealed class WorkGiver_RestoreAppearance : WorkGiver_Scanner
    {
        private static readonly Dictionary<int, CleanRun> runs = new Dictionary<int, CleanRun>();

        internal static void Forget()
        {
            runs.Clear();
        }

        internal static CleanRun RunOf(Pawn pawn)
        {
            CleanRun run;
            runs.TryGetValue(pawn.thingIDNumber, out run);
            return run;
        }

        internal static void ForgetRun(Pawn pawn)
        {
            runs.Remove(pawn.thingIDNumber);
        }

        public override Job NonScanJob(Pawn pawn)
        {
            Map map = pawn.Map;
            if (map == null || UpkeepDefs.Job == null) return null;
            if (pawn.mindState != null && pawn.mindState.priorityWork != null && pawn.mindState.priorityWork.IsPrioritized) return null;
            IntVec3 at = pawn.Position;
            Thing thing = Nearest(this, pawn);
            IntVec3 cell = NearestCell(pawn);
            int thingFar = thing != null ? (thing.Position - at).LengthHorizontalSquared : -1;
            int cellFar = cell.IsValid ? (cell - at).LengthHorizontalSquared : -1;
            bool onThing = thingFar >= 0 && (cellFar < 0 || thingFar <= cellFar);
            int restore = onThing ? thingFar : cellFar;
            WorkGiver_Scanner cleaner = FilthCleaner(pawn);
            Thing filth = cleaner != null ? Nearest(cleaner, pawn) : null;
            int filthFar = filth != null ? (filth.Position - at).LengthHorizontalSquared : -1;
            CleanRun run = RunOf(pawn);
            CleanKind kind = CleanMix.Pick(restore, filthFar, run);
            Job job = null;
            if (kind == CleanKind.Filth)
            {
                job = cleaner.JobOnThing(pawn, filth, false);
                if (job != null) job.workGiverDef = cleaner.def;
                else kind = restore >= 0 ? CleanKind.Restore : CleanKind.None;
            }
            if (kind == CleanKind.Restore)
            {
                job = onThing ? JobOnThing(pawn, thing, false) : JobOnCell(pawn, cell, false);
                if (job != null) job.workGiverDef = def;
            }
            if (job == null) return null;
            runs[pawn.thingIDNumber] = CleanMix.After(run, kind, restore >= 0 && filthFar >= 0);
            return job;
        }

        private static Thing Nearest(WorkGiver_Scanner scanner, Pawn pawn)
        {
            IEnumerable<Thing> things = scanner.PotentialWorkThingsGlobal(pawn);
            Predicate<Thing> validator = t => !t.IsForbidden(pawn) && scanner.HasJobOnThing(pawn, t, false);
            return GenClosest.ClosestThingReachable(pawn.Position, pawn.Map, scanner.PotentialWorkThingRequest, scanner.PathEndMode,
                TraverseParms.For(pawn, scanner.MaxPathDanger(pawn)), 9999f, validator, things, 0,
                scanner.MaxRegionsToScanBeforeGlobalSearch, things != null);
        }

        private IntVec3 NearestCell(Pawn pawn)
        {
            IntVec3 at = pawn.Position, best = IntVec3.Invalid;
            int bestFar = int.MaxValue;
            foreach (IntVec3 c in PotentialWorkCellsGlobal(pawn))
            {
                int far = (c - at).LengthHorizontalSquared;
                if (far >= bestFar || c.IsForbidden(pawn) || !HasJobOnCell(pawn, c, false)) continue;
                best = c;
                bestFar = far;
            }
            return best;
        }

        private WorkGiver_Scanner FilthCleaner(Pawn pawn)
        {
            if (pawn.workSettings == null || !pawn.workSettings.EverWork) return null;
            List<WorkGiver> givers = pawn.workSettings.WorkGiversInOrderNormal;
            for (int i = 0; i < givers.Count; i++)
            {
                var cleaner = givers[i] as WorkGiver_CleanFilth;
                if (cleaner == null || cleaner.def.workType != def.workType) continue;
                return CanUse(pawn, cleaner) ? cleaner : null;
            }
            return null;
        }

        private static bool CanUse(Pawn pawn, WorkGiver giver)
        {
            WorkGiverDef d = giver.def;
            if (!d.nonColonistsCanDo && !pawn.IsColonist && !pawn.IsColonyMech && !pawn.IsColonySubhuman) return false;
            if (pawn.WorkTagIsDisabled(d.workTags)) return false;
            if (d.workType != null && pawn.WorkTypeIsDisabled(d.workType)) return false;
            if (giver.ShouldSkip(pawn, false)) return false;
            if (giver.MissingRequiredCapacity(pawn) != null) return false;
            if (pawn.RaceProps.IsMechanoid && !d.canBeDoneByMechs) return false;
            return true;
        }

        public override PathEndMode PathEndMode
        {
            get { return PathEndMode.Touch; }
        }

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            if (!UpkeepSwitch.Enabled || UpkeepDefs.Job == null) return true;
            DesignationManager designations = pawn.Map.designationManager;
            return !Any(designations, UpkeepDefs.Designation) && !Any(designations, UpkeepDefs.BridgeDesignation)
                && !Any(designations, UpkeepDefs.AutoDesignation) && !Any(designations, UpkeepDefs.AutoCellDesignation);
        }

        private static bool Any(DesignationManager designations, DesignationDef def)
        {
            return def != null && designations.AnySpawnedDesignationOfDef(def);
        }

        private static bool Paused(Map map)
        {
            MapComponent_WeatheringUpkeep record = MapComponent_WeatheringUpkeep.For(map);
            return record != null && record.Auto.Paused(Find.TickManager.TicksGame);
        }

        public override IEnumerable<IntVec3> PotentialWorkCellsGlobal(Pawn pawn)
        {
            DesignationManager designations = pawn.Map.designationManager;
            DesignationDef def = UpkeepDefs.BridgeDesignation;
            if (def != null)
                foreach (Designation designation in designations.SpawnedDesignationsOfDef(def))
                    yield return designation.target.Cell;
            DesignationDef auto = UpkeepDefs.AutoCellDesignation;
            if (auto == null || !designations.AnySpawnedDesignationOfDef(auto) || Paused(pawn.Map)) yield break;
            foreach (Designation designation in designations.SpawnedDesignationsOfDef(auto))
                yield return designation.target.Cell;
        }

        public override bool HasJobOnCell(Pawn pawn, IntVec3 c, bool forced = false)
        {
            Map map = pawn.Map;
            DesignationDef def = UpkeepDefs.BridgeDesignation, auto = UpkeepDefs.AutoCellDesignation;
            if (def == null) return false;
            bool byMod = map.designationManager.DesignationAt(c, def) == null;
            if (byMod && (auto == null || map.designationManager.DesignationAt(c, auto) == null)) return false;
            if (!forced && (MapComponent_WeatheringUpkeep.SetAsideCell(map, c) || byMod && Paused(map))) return false;
            if (c.IsForbidden(pawn)) return false;
            if (!pawn.CanReach(c, PathEndMode.Touch, forced ? Danger.Deadly : MaxPathDanger(pawn))) return false;
            return !JobDriver_RestoreAppearance.TakenByAnother(map, c, pawn);
        }

        public override Job JobOnCell(Pawn pawn, IntVec3 cell, bool forced = false)
        {
            JobDef job = UpkeepDefs.Job;
            return job != null ? JobMaker.MakeJob(job, cell) : null;
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            DesignationManager designations = pawn.Map.designationManager;
            DesignationDef def = UpkeepDefs.Designation;
            if (def != null)
                foreach (Designation designation in designations.SpawnedDesignationsOfDef(def))
                    yield return designation.target.Thing;
            DesignationDef auto = UpkeepDefs.AutoDesignation;
            if (auto == null || !designations.AnySpawnedDesignationOfDef(auto) || Paused(pawn.Map)) yield break;
            foreach (Designation designation in designations.SpawnedDesignationsOfDef(auto))
                yield return designation.target.Thing;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            DesignationDef def = UpkeepDefs.Designation, auto = UpkeepDefs.AutoDesignation;
            if (def == null || t == null || !t.Spawned) return false;
            DesignationManager designations = pawn.Map.designationManager;
            if (designations.DesignationOn(t, def) == null)
            {
                if (auto == null || designations.DesignationOn(t, auto) == null) return false;
                if (!forced && Paused(pawn.Map)) return false;
            }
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
