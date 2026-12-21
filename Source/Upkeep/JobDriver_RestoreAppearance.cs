using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Weathering.Core;
using Weathering.Render;

namespace Weathering.Upkeep
{
    internal sealed class JobDriver_RestoreAppearance : JobDriver
    {
        private float workLeft;
        private float totalWork;
        private byte drawnAtStart;

        internal float TotalWork { get { return totalWork; } }
        internal byte DrawnAtStart { get { return drawnAtStart; } }

        private static readonly Dictionary<int, Pawn> working = new Dictionary<int, Pawn>();

        private static readonly Dictionary<long, Pawn> workingCells = new Dictionary<long, Pawn>();

        internal static System.Action<Pawn, LocalTargetInfo, JobCondition, int> Ended;

        internal static void Forget()
        {
            working.Clear();
            workingCells.Clear();
        }

        private static bool AtIt(Pawn who, Thing thing)
        {
            if (who == null || !who.Spawned || who.Dead) return false;
            Job job = who.CurJob;
            return job != null && job.def == UpkeepDefs.Job && job.targetA.HasThing && job.targetA.Thing == thing;
        }

        private static bool AtIt(Pawn who, Map map, IntVec3 cell)
        {
            if (who == null || !who.Spawned || who.Dead || who.Map != map) return false;
            Job job = who.CurJob;
            return job != null && job.def == UpkeepDefs.Job && !job.targetA.HasThing && job.targetA.Cell == cell;
        }

        private static long CellKey(Map map, IntVec3 cell)
        {
            return ((long)map.uniqueID << 32) | (uint)map.cellIndices.CellToIndex(cell);
        }

        internal static bool TakenByAnother(Map map, IntVec3 cell, Pawn asking)
        {
            if (map == null) return false;
            long key = CellKey(map, cell);
            Pawn who;
            if (!workingCells.TryGetValue(key, out who) || who == asking) return false;
            if (AtIt(who, map, cell)) return true;
            workingCells.Remove(key);
            return false;
        }

        internal static bool TakenByAnother(Thing thing, Pawn asking)
        {
            Pawn who;
            if (thing == null || !working.TryGetValue(thing.thingIDNumber, out who) || who == asking) return false;
            if (AtIt(who, thing)) return true;
            working.Remove(thing.thingIDNumber);
            return false;
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            bool onCell = !job.targetA.HasThing;
            DesignationDef def = onCell ? UpkeepDefs.BridgeDesignation : UpkeepDefs.Designation;
            Thing claimed = job.targetA.Thing;
            Map here = pawn.Map;
            IntVec3 cell = job.targetA.Cell;
            long claimedCell = onCell && here != null ? CellKey(here, cell) : -1L;
            if (claimed != null) working[claimed.thingIDNumber] = pawn;
            else if (claimedCell >= 0L) workingCells[claimedCell] = pawn;
            int began = Find.TickManager.TicksGame;
            AddFinishAction(delegate(JobCondition condition)
            {
                System.Action<Pawn, LocalTargetInfo, JobCondition, int> ended = Ended;
                if (ended != null) ended(pawn, job.targetA, condition, Find.TickManager.TicksGame - began);
                if (claimed != null) MapComponent_WeatheringUpkeep.JobEnded(claimed, here, condition, job.playerForced);
                else if (onCell) MapComponent_WeatheringUpkeep.CellJobEnded(here, cell, condition, job.playerForced);
                Pawn who;
                if (claimed != null && working.TryGetValue(claimed.thingIDNumber, out who) && who == pawn) working.Remove(claimed.thingIDNumber);
                if (claimedCell >= 0L && workingCells.TryGetValue(claimedCell, out who) && who == pawn) workingCells.Remove(claimedCell);
            });
            if (onCell)
            {
                AddEndCondition(delegate
                {
                    if (job.ignoreDesignations) return JobCondition.Ongoing;
                    Map at = pawn.Map;
                    if (at == null) return JobCondition.Incompletable;
                    return UpkeepDefs.OrderedCell(at, cell) ? JobCondition.Ongoing : JobCondition.Incompletable;
                });
                yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.Touch);
            }
            else
            {
                AddEndCondition(delegate
                {
                    if (job.ignoreDesignations) return JobCondition.Ongoing;
                    Thing thing = job.targetA.Thing;
                    if (thing == null || !thing.Spawned) return JobCondition.Incompletable;
                    return UpkeepDefs.Ordered(thing) ? JobCondition.Ongoing : JobCondition.Incompletable;
                });
                this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
                yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            }

            Toil work = ToilMaker.MakeToil("RestoreAppearance").FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
            work.initAction = delegate
            {
                if (!(totalWork > 0f))
                {
                    drawnAtStart = DrawnOn(pawn.Map, onCell, cell, job.targetA.Thing);
                    totalWork = RestoreWork.For(drawnAtStart);
                    workLeft = totalWork;
                }
            };
            work.tickIntervalAction = delegate(int delta)
            {
                workLeft -= pawn.GetStatValue(StatDefOf.CleaningSpeed) * delta;
                if (workLeft <= 0f) ReadyForNextToil();
            };
            work.defaultCompleteMode = ToilCompleteMode.Never;
            work.WithEffect(EffecterDefOf.Clean, TargetIndex.A);
            work.PlaySustainerOrSound(() => SoundDefOf.Interact_CleanFilth);
            work.WithProgressBar(TargetIndex.A, () => totalWork > 0f ? 1f - workLeft / totalWork : 0f);
            yield return work;

            Toil done = ToilMaker.MakeToil("RestoreAppearanceDone");
            done.initAction = delegate
            {
                if (onCell)
                {
                    Map at = pawn.Map;
                    if (at == null) return;
                    MapComponent_WeatheringUpkeep noted = MapComponent_WeatheringUpkeep.For(at);
                    if (noted != null) noted.RestoreCell(cell);
                    if (def != null) at.designationManager.TryRemoveDesignation(cell, def);
                    if (UpkeepDefs.AutoCellDesignation != null) at.designationManager.TryRemoveDesignation(cell, UpkeepDefs.AutoCellDesignation);
                    return;
                }
                var building = job.targetA.Thing as Building;
                if (building == null || !building.Spawned) return;
                Map map = building.Map;
                MapComponent_WeatheringUpkeep record = MapComponent_WeatheringUpkeep.For(map);
                if (record != null) record.Restore(building);
                if (def != null) map.designationManager.TryRemoveDesignationOn(building, def);
                if (UpkeepDefs.AutoDesignation != null) map.designationManager.TryRemoveDesignationOn(building, UpkeepDefs.AutoDesignation);
            };
            done.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return done;
        }

        internal static byte DrawnOn(Map map, bool onCell, IntVec3 cell, Thing thing)
        {
            MapDrawLayer_WeatheringDriver driver = map != null ? MapDrawLayer_WeatheringDriver.For(map) : null;
            if (driver == null) return 0;
            if (onCell) return cell.InBounds(map) ? driver.FloorShownAt(map.cellIndices.CellToIndex(cell)) : (byte)0;
            return thing != null ? driver.DrawnOf(thing.thingIDNumber) : (byte)0;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref workLeft, "workLeft", 0f);
            Scribe_Values.Look(ref totalWork, "totalWork", 0f);
        }
    }
}
