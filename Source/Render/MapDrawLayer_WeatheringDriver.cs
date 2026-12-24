using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Model;
using Weathering.Sources;

namespace Weathering.Render
{
    internal sealed class MapDrawLayer_WeatheringDriver : MapDrawLayer
    {
        private const int DirtyPerFrame = 4;
        private const int MarkPerFrame = 64;

        internal static bool Budgeted = true;

        internal struct Moment
        {
            public int epoch;
            public int epochTick;
            public long stamp;
            public MapFacts facts;
            public Aftermath weather;
        }

        internal static int DevSerial;

        internal readonly EpochMemory Memory = new EpochMemory();

        private static int pumpedFrame = -1;
        private static int meteredFrame = -1;

        internal readonly PrintCapture Capture = new PrintCapture();

        internal readonly RealtimeOverlay Realtime = new RealtimeOverlay();
        internal readonly BonesOverlay Bones = new BonesOverlay();

        private readonly Queue<IntVec3> rebake = new Queue<IntVec3>();
        private readonly HashSet<int> queued = new HashSet<int>();
        private int seenReady;
        private int seenLost;

        private MapFacts facts;
        private int factsEpoch = int.MinValue;
        private int factsPeriod;
        private bool seen;
        private int seenEpoch;
        private long seenStamp;
        private int seenWeather;

        public MapDrawLayer_WeatheringDriver(Map map) : base(map)
        {
        }

        internal Map OwnMap { get { return Map; } }

        private bool prepareAsked;

        public override void Regenerate()
        {
            if (prepareAsked) return;
            prepareAsked = true;
            try
            {
                MapPreparation.Ask(this);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Asking for the weathering of a map to be prepared while it loads failed. It is made during play instead: " + e, 0x5758000A);
            }
        }

        internal void BakeEverySection()
        {
            Map map = Map;
            SectionLayer_Weathering.BakeNow = true;
            long began = Meter.Now();
            LastAtlasBakeMs = 0;
            try
            {
                map.mapDrawer.RegenerateLayerNow(typeof(SectionLayer_Weathering));
                LastWholeBakeMs = Meter.Ms(Meter.Now() - began);
                if (LinkTiles.Pending)
                {
                    long again = Meter.Now();
                    while (LinkTiles.ReadOne()) { }
                    map.mapDrawer.RegenerateLayerNow(typeof(SectionLayer_Weathering));
                    LastAtlasBakeMs = Meter.Ms(Meter.Now() - again);
                }
            }
            finally
            {
                SectionLayer_Weathering.BakeNow = false;
            }
        }

        internal static double LastWholeBakeMs, LastAtlasBakeMs;

        internal void BakedEverySection()
        {
            rebake.Clear();
            queued.Clear();
        }

        private bool listening;

        private void OnBuildingGone(Building building)
        {
            Realtime.Changed();
        }

        internal static float HideThingsBeyond;

        internal bool ThingsHidden { get; private set; }

        private void HideFar()
        {
            float beyond = HideThingsBeyond;
            bool hide = beyond > 0f && Find.CameraDriver.RootSize > beyond;
            if (hide == ThingsHidden) return;
            ThingsHidden = hide;
            Map map = Map;
            for (int x = 0; x < map.Size.x; x += Section.Size)
                for (int z = 0; z < map.Size.z; z += Section.Size)
                {
                    Section section = map.mapDrawer.SectionAt(new IntVec3(x, 0, z));
                    var layer = section != null ? section.GetLayer(typeof(SectionLayer_Weathering)) as SectionLayer_Weathering : null;
                    if (layer != null) layer.ShowThings(!hide);
                }
            Realtime.Changed();
        }

        public override void DrawLayer()
        {
            try
            {
                if (!listening)
                {
                    listening = true;
                    Map map = Map;
                    if (map != null && map.events != null) map.events.BuildingDespawned += OnBuildingGone;
                }
                HideFar();
                Pump();
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] The per-frame step failed: " + e, 0x57580002);
            }
            try
            {
                if (!ThingsHidden) Realtime.Draw(this, Map);
                else Realtime.quads = 0;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Drawing the weathering of doors and real-time things failed: " + e, 0x57580003);
            }
            if (Tuning.Current.looseBones || Bones.Active)
            {
                Meter.Begin(Meter.Draw);
                try
                {
                    Bones.Draw(this, Map);
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("[Weathering] Drawing the weathering of corpses failed: " + e, 0x57580009);
                }
                Meter.End(Meter.Draw);
            }
            int frame = Time.frameCount;
            if (meteredFrame != frame)
            {
                meteredFrame = frame;
                Meter.NextFrame(Time.unscaledDeltaTime);
            }
        }

        internal static MapDrawLayer_WeatheringDriver For(Map map)
        {
            if (map == null || map.mapDrawer == null) return null;
            try
            {
                return map.mapDrawer.GetGlobalLayer<MapDrawLayer_WeatheringDriver>();
            }
            catch (NullReferenceException)
            {
                return null;
            }
        }

        internal Moment Now()
        {
            int period = Schedule.PeriodTicks(Tuning.Current.updateDays);
            TickManager ticks = Find.TickManager;
            int epoch = Schedule.Epoch(ticks != null ? ticks.TicksGame : 0, period);
            if (facts == null || epoch != factsEpoch || period != factsPeriod)
            {
                facts = MapFacts.Read(Map, Schedule.EpochTick(epoch, period), period);
                factsEpoch = epoch;
                factsPeriod = period;
            }
            return new Moment
            {
                epoch = epoch,
                epochTick = Schedule.EpochTick(epoch, period),
                stamp = ((long)DevSerial << 32) | (uint)Tuning.Version,
                facts = facts,
                weather = WeatheringModel.WeatherOf(Map),
            };
        }

        internal void RebakeAll()
        {
            rebake.Clear();
            queued.Clear();
            IntVec3 size = Map.Size;
            for (int x = 0; x < size.x; x += Section.Size)
                for (int z = 0; z < size.z; z += Section.Size)
                    PutOff(new IntVec3(x, 0, z));
        }

        internal readonly HashSet<int> Marked = new HashSet<int>();

        private readonly Dictionary<int, Noted> shown = new Dictionary<int, Noted>();

        private struct Noted
        {
            public byte most, due;
            public long stamp;
        }

        private static long StampNow { get { return ((long)DevSerial << 32) | (uint)Tuning.Version; } }

        internal void Mark(int id, bool shows)
        {
            if (shows) Marked.Add(id);
            else
            {
                Marked.Remove(id);
                shown.Remove(id);
            }
        }

        internal void Mark(int id, Amounts amounts)
        {
            bool ivyStays = Tuning.Current.keepIvy;
            Mark(id, AutoRule.Drawn(amounts, ivyStays), AutoRule.Weighed(amounts, ivyStays));
        }

        internal void Mark(int id, byte most, byte due)
        {
            if (most >= Channel.MinVisible)
            {
                Marked.Add(id);
                shown[id] = new Noted { most = most, due = due, stamp = StampNow };
            }
            else
            {
                Marked.Remove(id);
                shown.Remove(id);
            }
        }

        internal void MarkMore(int id, byte most, byte due)
        {
            if (most < Channel.MinVisible) return;
            Marked.Add(id);
            long stamp = StampNow;
            Noted before;
            if (!shown.TryGetValue(id, out before) || before.stamp != stamp)
                shown[id] = new Noted { most = most, due = due, stamp = stamp };
            else if (before.most < most || before.due < due)
                shown[id] = new Noted { most = before.most > most ? before.most : most, due = before.due > due ? before.due : due, stamp = stamp };
        }

        internal byte ShownOf(int id)
        {
            Noted noted;
            return shown.TryGetValue(id, out noted) && noted.stamp == StampNow ? noted.due : (byte)0;
        }

        internal byte DrawnOf(int id)
        {
            Noted noted;
            return shown.TryGetValue(id, out noted) && noted.stamp == StampNow ? noted.most : (byte)0;
        }

        internal readonly HashSet<int> MarkedCells = new HashSet<int>();

        private byte[] floorShown;

        internal byte[] FloorShownGrid()
        {
            int size = Map.cellIndices.NumGridCells;
            if (floorShown == null || floorShown.Length != size) floorShown = new byte[size];
            return floorShown;
        }

        internal byte FloorShownAt(int index)
        {
            byte[] shown = floorShown;
            return shown != null && index >= 0 && index < shown.Length ? shown[index] : (byte)0;
        }

        internal void MarkCell(int index, bool shows)
        {
            if (shows) MarkedCells.Add(index);
            else MarkedCells.Remove(index);
        }

        internal void RestoredAt(IntVec3 cell)
        {
            int index = Map.cellIndices.CellToIndex(cell);
            MarkedCells.Remove(index);
            if (floorShown != null && index >= 0 && index < floorShown.Length) floorShown[index] = 0;
            CellRect around = CellRect.SingleCell(cell).ExpandedBy(1).ClipInsideMap(Map);
            for (int z = around.minZ / Section.Size; z <= around.maxZ / Section.Size; z++)
                for (int x = around.minX / Section.Size; x <= around.maxX / Section.Size; x++)
                    PutOff(new IntVec3(x * Section.Size, 0, z * Section.Size));
        }

        internal void Restored(Building building)
        {
            int id = building.thingIDNumber;
            Marked.Remove(id);
            shown.Remove(id);
            Realtime.Forget(id);
            CellRect around = building.OccupiedRect().ExpandedBy(FloorRule.Radius).ClipInsideMap(building.Map);
            for (int z = around.minZ / Section.Size; z <= around.maxZ / Section.Size; z++)
                for (int x = around.minX / Section.Size; x <= around.maxX / Section.Size; x++)
                    PutOff(new IntVec3(x * Section.Size, 0, z * Section.Size));
        }

        internal void RestoredAll()
        {
            Marked.Clear();
            shown.Clear();
            MarkedCells.Clear();
            if (floorShown != null) Array.Clear(floorShown, 0, floorShown.Length);
            Realtime.Changed();
        }

        internal void Invalidate(CellRect area)
        {
            Map map = Map;
            area = area.ClipInsideMap(map);
            if (area.IsEmpty) return;
            foreach (IntVec3 cell in area)
            {
                List<Thing> here = map.thingGrid.ThingsListAtFast(cell);
                for (int i = 0; i < here.Count; i++)
                {
                    var building = here[i] as Building;
                    if (building == null) continue;
                    int id = building.thingIDNumber;
                    for (int p = 0; p < Places.Count; p++) Memory.Forget(Places.Key(id, (Place)p));
                    Realtime.Forget(id);
                }
            }
            CellRect around = area.ExpandedBy(FloorRule.Radius).ClipInsideMap(map);
            for (int z = around.minZ / Section.Size; z <= around.maxZ / Section.Size; z++)
                for (int x = around.minX / Section.Size; x <= around.maxX / Section.Size; x++)
                    PutOff(new IntVec3(x * Section.Size, 0, z * Section.Size));
        }

        internal void PutOff(IntVec3 cell)
        {
            if (queued.Add(KeyOf(cell))) rebake.Enqueue(cell);
        }

        private static int KeyOf(IntVec3 cell)
        {
            return cell.x / Section.Size + 4096 * (cell.z / Section.Size);
        }

        internal int PendingRebakes { get { return rebake.Count; } }

        private void Pump()
        {
            int frame = Time.frameCount;
            if (pumpedFrame != frame)
            {
                pumpedFrame = frame;
                Meter.Begin(Meter.Cache);
                try
                {
                    float wetness, warmth, dryness, chill;
                    WeatheringModel.ClimateOf(facts ?? Now().facts, out wetness, out warmth, out dryness, out chill);
                    OverlayMaterials.Fresh(wetness, warmth, dryness, chill);
                    MapCache.Pump();
                }
                finally
                {
                    Meter.End(Meter.Cache);
                }
            }
            Meter.Begin(Meter.Pump);
            try
            {
                Step();
            }
            finally
            {
                Meter.End(Meter.Pump);
            }
        }

        private void Step()
        {
            if (seenLost != MapCache.LostVersion)
            {
                seenLost = MapCache.LostVersion;
                seenReady = MapCache.ReadyVersion;
                RebakeAll();
            }
            else if (seenReady != MapCache.ReadyVersion)
            {
                seenReady = MapCache.ReadyVersion;
                QueueWaitingSections();
            }

            Moment moment = Now();
            if (!seen)
            {
                seen = true;
                seenEpoch = moment.epoch;
                seenStamp = moment.stamp;
                seenWeather = moment.weather.Packed;
            }
            else if (moment.epoch != seenEpoch || moment.stamp != seenStamp)
            {
                seenEpoch = moment.epoch;
                seenStamp = moment.stamp;
                seenWeather = moment.weather.Packed;
                RebakeAll();
            }
            else if (moment.weather.Packed != seenWeather)
            {
                seenWeather = moment.weather.Packed;
                RebakeAll();
            }

            Map map = Map;
            ulong flag = OverlayMaterials.OwnFlag;
            if (rebake.Count == 0) return;
            int bakes = Budgeted ? Meter.BakesPerFrame : DirtyPerFrame;
            int marks = Budgeted ? MarkPerFrame : 0;
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(Section.Size);
            while (rebake.Count > 0 && bakes > 0)
            {
                IntVec3 cell = rebake.Peek();
                bool seen = !Budgeted || view.Contains(cell) || view.Contains(new IntVec3(cell.x + Section.Size - 1, 0, cell.z + Section.Size - 1));
                if (seen) bakes--;
                else if (marks-- <= 0) break;
                rebake.Dequeue();
                queued.Remove(KeyOf(cell));
                if (flag != 0UL)
                {
                    map.mapDrawer.MapMeshDirty(cell, flag, false, false);
                }
                else
                {
                    Section section = map.mapDrawer.SectionAt(cell);
                    var layer = (section != null ? section.GetLayer(typeof(SectionLayer_Weathering)) : null) as SectionLayer_Weathering;
                    if (layer != null)
                    {
                        layer.owed = true;
                        section.RegenerateSingleLayer(layer);
                    }
                }
            }
        }

        private void QueueWaitingSections()
        {
            Map map = Map;
            IntVec3 size = map.Size;
            for (int x = 0; x < size.x; x += Section.Size)
            {
                for (int z = 0; z < size.z; z += Section.Size)
                {
                    var cell = new IntVec3(x, 0, z);
                    Section section = map.mapDrawer.SectionAt(cell);
                    var layer = section != null ? section.GetLayer(typeof(SectionLayer_Weathering)) as SectionLayer_Weathering : null;
                    if (layer != null && layer.waiting) PutOff(cell);
                }
            }
        }
    }
}
