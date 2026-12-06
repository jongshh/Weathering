using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Weathering.Upkeep
{
    internal sealed class JobDriver_RestoreAppearance : JobDriver
    {
        internal const float Work = 180f;

        private float workLeft;
        private float totalWork;

        private static readonly Dictionary<int, int> working = new Dictionary<int, int>();

        private static readonly Dictionary<long, int> workingCells = new Dictionary<long, int>();

        private static long CellKey(Map map, IntVec3 cell)
        {
            return ((long)map.uniqueID << 32) | (uint)map.cellIndices.CellToIndex(cell);
        }

        internal static bool TakenByAnother(Map map, IntVec3 cell, Pawn asking)
        {
            int who;
            return map != null && workingCells.TryGetValue(CellKey(map, cell), out who) && who != asking.thingIDNumber;
        }

        internal static bool TakenByAnother(Thing thing, Pawn asking)
        {
            int who;
            return thing != null && working.TryGetValue(thing.thingIDNumber, out who) && who != asking.thingIDNumber;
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
            if (claimed != null) working[claimed.thingIDNumber] = pawn.thingIDNumber;
            else if (claimedCell >= 0L) workingCells[claimedCell] = pawn.thingIDNumber;
            AddFinishAction(delegate(JobCondition condition)
            {
                int who;
                if (claimed != null && working.TryGetValue(claimed.thingIDNumber, out who) && who == pawn.thingIDNumber) working.Remove(claimed.thingIDNumber);
                if (claimedCell >= 0L && workingCells.TryGetValue(claimedCell, out who) && who == pawn.thingIDNumber) workingCells.Remove(claimedCell);
            });
            if (onCell)
            {
                if (def != null) this.FailOnCellMissingDesignation(TargetIndex.A, def);
                yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.Touch);
            }
            else
            {
                AddEndCondition(delegate
                {
                    if (job.ignoreDesignations) return JobCondition.Ongoing;
                    Thing thing = job.targetA.Thing;
                    if (thing == null || !thing.Spawned) return JobCondition.Incompletable;
                    if (def != null && thing.Map.designationManager.DesignationOn(thing, def) != null) return JobCondition.Ongoing;
                    return MapComponent_WeatheringUpkeep.AutoWanted(thing) ? JobCondition.Ongoing : JobCondition.Incompletable;
                });
                this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
                yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            }

            Toil work = ToilMaker.MakeToil("RestoreAppearance").FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
            work.initAction = delegate
            {
                if (!(totalWork > 0f))
                {
                    totalWork = Work;
                    workLeft = Work;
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
                    if (noted != null) noted.RestoreBridge(cell);
                    if (def != null) at.designationManager.TryRemoveDesignation(cell, def);
                    return;
                }
                var building = job.targetA.Thing as Building;
                if (building == null || !building.Spawned) return;
                Map map = building.Map;
                MapComponent_WeatheringUpkeep record = MapComponent_WeatheringUpkeep.For(map);
                if (record != null) record.Restore(building);
                if (def != null) map.designationManager.TryRemoveDesignationOn(building, def);
            };
            done.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return done;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref workLeft, "workLeft", 0f);
            Scribe_Values.Look(ref totalWork, "totalWork", 0f);
        }
    }
}
