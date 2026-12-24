using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;
using Weathering.Core;
using Weathering.Model;
using Weathering.Render;
using Weathering.Sources;

namespace Weathering.Upkeep
{
    internal sealed class MapComponent_WeatheringUpkeep : MapComponent
    {
        private readonly CleanLedger ledger = new CleanLedger();
        private readonly CleanLedger ivyKept = new CleanLedger();
        private readonly ShipLedger ship = new ShipLedger();
        private readonly CleanLedger bridges = new CleanLedger();
        private readonly FloorAges floors = new FloorAges();
        private byte[] savedFloors;
        private readonly PlacePasts pasts = new PlacePasts();
        private byte[] savedPasts;
        private int pastCursor, pastEvents, pastLookFrom, pastLookedTick = int.MinValue;
        private int autoCellCursor;
        private int generatedUpTo = -1;
        private RestoreZone zone;
        private int autoCursor;
        private readonly AutoOrders autoOrders = new AutoOrders();
        private Dictionary<int, int> saved, savedIvyKept, savedOrigins, savedLandings, savedBridges, savedChunks, savedStripped;
        private readonly CleanLedger chunkCells = new CleanLedger();
        private readonly Dictionary<int, long> chunkKnown = new Dictionary<int, long>();
        private bool chunksBound, generatedHere;
        private readonly CleanLedger stripped = new CleanLedger();
        private bool listening;

        private static object flight;

        internal static int LastNoted = -1, LastNotedTick = -1, LastTaken, LastTakenTick = -1, Despawns, Spawns;
        internal static int LastZoneNoted = -1, LastZonePlaced = -1;
        internal static string LastFailure = "none";

        internal bool Listening
        {
            get { return listening; }
        }

        private static Dictionary<int, int> InFlight()
        {
            GameComponent_WeatheringUpkeep kept = GameComponent_WeatheringUpkeep.Now;
            return kept != null ? kept.InFlight : null;
        }
        private static MapComponent_WeatheringUpkeep last;

        public MapComponent_WeatheringUpkeep(Map map) : base(map)
        {
            autoOrders.map = map;
        }

        internal int Count
        {
            get { return ledger.Count; }
        }

        internal int BridgeCount
        {
            get { return bridges.Count; }
        }

        internal int FloorCount
        {
            get { return floors.Count; }
        }

        internal static bool LaidFloor(TerrainDef terrain)
        {
            return terrain != null && terrain.IsFloor && !terrain.bridge;
        }

        internal static bool Restorable(Map map, IntVec3 cell)
        {
            if (map == null || !cell.InBounds(map)) return false;
            Func<TerrainDef, bool> leftOut = FloorFacts.LeftOut;
            TerrainDef foundation = map.terrainGrid.FoundationAt(cell);
            if (foundation != null && foundation.bridge && (leftOut == null || !leftOut(foundation))) return true;
            TerrainDef top = map.terrainGrid.TerrainAt(cell);
            return LaidFloor(top) && (leftOut == null || !leftOut(top));
        }

        internal static PlacePast PastAt(Map map, IntVec3 cell)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            if (component == null) return default(PlacePast);
            int index = map.cellIndices.CellToIndex(cell);
            component.RoomsMayHaveChanged();
            if (component.pasts.Unsettled)
            {
                component.pasts.Size(map.cellIndices.NumGridCells);
                component.pasts.Look(index, Weatherable.StateOf(map, cell), Find.TickManager.TicksGame);
            }
            return component.pasts.Count > 0 ? component.pasts.Of(index) : default(PlacePast);
        }

        private void PlacesMayChange()
        {
            pastEvents++;
            pasts.Unsettled = true;
        }

        private int roomsSeen = -1;

        private void RoomsMayHaveChanged()
        {
            int rooms = map.regionGrid.AllRooms.Count;
            if (rooms == roomsSeen) return;
            roomsSeen = rooms;
            PlacesMayChange();
        }

        internal void LookBeforeSaving()
        {
            try
            {
                RoomsMayHaveChanged();
                if (!pasts.Unsettled) return;
                CellIndices indices = map.cellIndices;
                int size = indices.NumGridCells, now = Find.TickManager.TicksGame;
                pasts.Size(size);
                for (int i = 0; i < size; i++) pasts.Look(i, Weatherable.StateOf(map, indices.IndexToCell(i)), now);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Looking at what the cells of a map are before saving failed. The last change of a room may not be in this save: " + e, 0x57580913);
            }
        }

        internal void LookAtPlaces()
        {
            int size = map.cellIndices.NumGridCells;
            if (size <= 0) return;
            pasts.Size(size);
            RoomsMayHaveChanged();
            int now = Find.TickManager.TicksGame;
            if (!pasts.Unsettled)
            {
                if (pastLookedTick != int.MinValue && now - pastLookedTick < PastRule.LookEveryTicks && now >= pastLookedTick) return;
                pasts.Unsettled = true;
            }
            if (pastCursor <= 0 || pastCursor >= size)
            {
                pastCursor = 0;
                pastLookFrom = pastEvents;
            }
            Meter.Begin(Meter.Past);
            try
            {
                CellIndices indices = map.cellIndices;
                long began = Meter.Now();
                while (pastCursor < size)
                {
                    pasts.Look(pastCursor, Weatherable.StateOf(map, indices.IndexToCell(pastCursor)), now);
                    pastCursor++;
                    if ((pastCursor & 63) == 0 && Meter.Ms(Meter.Now() - began) >= PastRule.LookBudgetMs) break;
                }
            }
            finally
            {
                Meter.End(Meter.Past);
            }
            if (pastCursor < size) return;
            pastCursor = 0;
            pastLookedTick = now;
            LooksDone++;
            if (pastEvents == pastLookFrom) pasts.Unsettled = false;
        }

        internal static int LooksDone;

        internal bool PlacesUnsettled
        {
            get { return pasts.Unsettled; }
        }

        internal int PastCount
        {
            get { return pasts.Count; }
        }

        internal PlacePast PastHeld(IntVec3 cell)
        {
            return pasts.Count > 0 ? pasts.Of(map.cellIndices.CellToIndex(cell)) : default(PlacePast);
        }

        internal void PlacesUnsettledNow() { PlacesMayChange(); }

        internal void Listen(bool on)
        {
            map.events.BuildingDespawned -= OnDespawned;
            map.events.BuildingSpawned -= OnSpawned;
            if (!on) return;
            map.events.BuildingDespawned += OnDespawned;
            map.events.BuildingSpawned += OnSpawned;
        }

        internal void HoldIvy(Building building, bool on)
        {
            if (on) ivyKept.Set(building.thingIDNumber, ledger.TickOf(building.thingIDNumber));
            else ivyKept.Remove(building.thingIDNumber);
        }

        internal void PutPast(IntVec3 cell, PlacePast past)
        {
            if (!cell.InBounds(map)) return;
            pasts.Put(map.cellIndices.CellToIndex(cell), past);
        }

        internal static int FloorLaidTick(Map map, IntVec3 cell)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            return component != null && component.floors.Count > 0 ? component.floors.TickOf(map.cellIndices.CellToIndex(cell)) : -1;
        }

        internal void PutFloors(CellRect area, int tick)
        {
            int size = map.cellIndices.NumGridCells;
            foreach (IntVec3 cell in area)
            {
                if (!cell.InBounds(map) || !LaidFloor(map.terrainGrid.TerrainAt(cell))) continue;
                floors.Put(map.cellIndices.CellToIndex(cell), tick, size);
            }
        }

        internal RestoreZone Zone
        {
            get { return zone ?? (zone = new RestoreZone(map)); }
        }

        internal AutoOrders Auto
        {
            get { return autoOrders; }
        }

        internal static bool AutoWanted(Thing thing)
        {
            if (thing == null || !thing.Spawned) return false;
            MapComponent_WeatheringUpkeep component = For(thing.Map);
            return component != null && AutoRestore.Wanted(component.map, component.zone, component.autoOrders, thing);
        }

        internal static void DesignatedByHand(Map map, Thing thing)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            if (component != null) component.autoOrders.Remove(thing);
        }

        internal static void DesignatedByHand(Map map, IntVec3 cell)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            if (component != null && cell.InBounds(map)) component.autoOrders.RemoveCell(map.cellIndices.CellToIndex(cell));
        }

        internal static void JobEnded(Thing thing, Map map, JobCondition condition, bool byHand)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            if (component == null) return;
            AutoOrders orders = component.autoOrders;
            if (condition == JobCondition.Succeeded)
            {
                orders.failsInRow = 0;
                return;
            }
            if (condition != JobCondition.Incompletable && condition != JobCondition.Errored && condition != JobCondition.ErroredPather) return;
            if (byHand || thing == null || !thing.Spawned || thing.Map != map) return;
            DesignationDef def = UpkeepDefs.Designation;
            bool ordered = orders.Has(thing);
            if (!ordered && (def == null || map.designationManager.DesignationOn(thing, def) == null)) return;
            int now = Find.TickManager.TicksGame;
            orders.SetAside(thing, now, AutoRule.AfterFailureTicks);
            if (++orders.failsInRow < AutoRule.MostFailures) return;
            orders.failsInRow = 0;
            orders.pausedUntil = now + AutoRule.AfterFailureTicks;
            Log.ErrorOnce("[Weathering] Restore jobs keep ending undone, one after another (the last: " + condition + " on " + thing.def.defName
                + "). Another mod may be ending or redirecting the job. The mod's own restore orders now wait an hour of game time whenever this happens.", 0x57580904);
        }

        internal static bool AutoWantedCell(Map map, IntVec3 cell)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            return component != null && AutoRestore.WantedCell(map, component.zone, component.autoOrders, cell);
        }

        internal static void CellJobEnded(Map map, IntVec3 cell, JobCondition condition, bool byHand)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            if (component == null || map == null || !cell.InBounds(map)) return;
            AutoOrders orders = component.autoOrders;
            if (condition == JobCondition.Succeeded)
            {
                orders.failsInRow = 0;
                return;
            }
            if (condition != JobCondition.Incompletable && condition != JobCondition.Errored && condition != JobCondition.ErroredPather) return;
            if (byHand) return;
            int index = map.cellIndices.CellToIndex(cell);
            DesignationDef def = UpkeepDefs.BridgeDesignation;
            bool ordered = orders.HasCell(index);
            if (!ordered && (def == null || map.designationManager.DesignationAt(cell, def) == null)) return;
            int now = Find.TickManager.TicksGame;
            orders.SetAsideCell(index, now, AutoRule.AfterFailureTicks);
            if (++orders.failsInRow < AutoRule.MostFailures) return;
            orders.failsInRow = 0;
            orders.pausedUntil = now + AutoRule.AfterFailureTicks;
            Log.ErrorOnce("[Weathering] Restore jobs keep ending undone, one after another (the last: " + condition + " on a floor cell). Another mod may be ending or redirecting the job. The mod's own restore orders now wait an hour of game time whenever this happens.", 0x57580909);
        }

        internal static bool SetAsideCell(Map map, IntVec3 cell)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            return component != null && component.autoOrders.IsSetAsideCell(map.cellIndices.CellToIndex(cell), Find.TickManager.TicksGame);
        }

        internal static bool SetAside(Thing thing)
        {
            MapComponent_WeatheringUpkeep component = For(thing.Map);
            return component != null && component.autoOrders.IsSetAside(thing, Find.TickManager.TicksGame);
        }

        internal static int ChunkPlaced(Thing chunk)
        {
            MapComponent_WeatheringUpkeep component = For(chunk.Map);
            if (component == null) return chunk.spawnedTick;
            if (!component.generatedHere && !component.chunksBound) component.BindChunks();
            long known;
            if (component.chunkKnown.TryGetValue(chunk.thingIDNumber, out known))
            {
                if ((int)(known >> 32) == chunk.spawnedTick) return (int)(known & 0xFFFFFFFFL);
                component.chunkKnown.Remove(chunk.thingIDNumber);
            }
            return chunk.spawnedTick;
        }

        private void BindChunks()
        {
            chunksBound = true;
            List<Thing> chunks = map.listerThings.ThingsInGroup(ThingRequestGroup.Chunk);
            for (int i = 0; i < chunks.Count; i++)
            {
                Thing chunk = chunks[i];
                if (chunk == null || !chunk.Spawned) continue;
                int tick = chunkCells.TickOf(map.cellIndices.CellToIndex(chunk.Position));
                chunkKnown[chunk.thingIDNumber] = ((long)chunk.spawnedTick << 32) | (uint)tick;
            }
            chunkCells.Replace(null);
        }

        internal int ChunkNotes { get { return chunkKnown.Count; } }
        internal int ChunkTicks
        {
            get
            {
                int count = 0;
                foreach (KeyValuePair<int, long> pair in chunkKnown)
                    if ((int)(pair.Value & 0xFFFFFFFFL) >= 0) count++;
                return count;
            }
        }
        internal int StrippedNotes { get { return stripped.Count; } }

        internal static int StrippedTick(Thing corpse)
        {
            MapComponent_WeatheringUpkeep component = For(corpse.Map);
            return component != null ? component.stripped.TickOf(corpse.thingIDNumber) : -1;
        }

        internal static void NoteStripped(Thing corpse)
        {
            MapComponent_WeatheringUpkeep component = For(corpse.Map);
            if (component != null) component.stripped.Set(corpse.thingIDNumber, Find.TickManager.TicksGame);
        }

        internal static int BridgeLaidTick(Map map, IntVec3 cell)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            return component != null && component.bridges.Count > 0 ? component.bridges.TickOf(map.cellIndices.CellToIndex(cell)) : -1;
        }

        private void OnTerrainChanged(IntVec3 cell)
        {
            PlacesMayChange();
            try
            {
                if (map == null || !cell.InBounds(map)) return;
                TerrainDef foundation = map.terrainGrid.FoundationAt(cell);
                int index = map.cellIndices.CellToIndex(cell);
                bool bridge = foundation != null && foundation.bridge;
                if (bridge)
                {
                    if (bridges.TickOf(index) < 0) bridges.Set(index, Find.TickManager.TicksGame);
                }
                else if (bridges.Count > 0) bridges.Remove(index);
                bool floor = LaidFloor(map.terrainGrid.TerrainAt(cell));
                if (floor && !GravshipPlacementUtility.placingGravship) floors.Set(index, Find.TickManager.TicksGame, map.cellIndices.NumGridCells);
                if (!bridge)
                {
                    DesignationDef order = UpkeepDefs.BridgeDesignation;
                    if (order != null && map.designationManager != null) map.designationManager.TryRemoveDesignation(cell, order);
                    autoOrders.RemoveCell(index);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Noting a bridge or a floor failed. Its age counts from when the map was made: " + e, 0x57580703);
            }
        }

        internal int ShipCount
        {
            get { return ship.Count; }
        }

        internal static int ShipOrigin(Building building)
        {
            MapComponent_WeatheringUpkeep component = For(building.Map);
            return component != null && component.ship.Count > 0 ? component.ship.OriginOf(building.thingIDNumber, building.spawnedTick) : ShipLedger.None;
        }

        internal static int ShipLanded(Building building)
        {
            MapComponent_WeatheringUpkeep component = For(building.Map);
            return component != null && component.ship.Count > 0 ? component.ship.LandedOf(building.thingIDNumber, building.spawnedTick) : ShipLedger.None;
        }

        internal static int GeneratedUpTo(Map map)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            return component != null ? component.generatedUpTo : -1;
        }

        public override void MapGenerated()
        {
            generatedHere = true;
            try
            {
                int highest = 0;
                List<Thing> things = map.listerThings.AllThings;
                for (int i = 0; i < things.Count; i++)
                    if (things[i].thingIDNumber > highest) highest = things[i].thingIDNumber;
                generatedUpTo = highest;
            }
            catch (Exception e)
            {
                generatedUpTo = -1;
                Log.ErrorOnce("[Weathering] Noting what a map was made with failed. What is put down at the tick the map was made counts as a ruin: " + e, 0x57580901);
            }
        }

        public override void FinalizeInit()
        {
            if (listening || map == null || map.events == null) return;
            map.events.BuildingDespawned += OnDespawned;
            map.events.BuildingSpawned += OnSpawned;
            map.events.TerrainChanged += OnTerrainChanged;
            map.events.RoofChanged += OnRoofChanged;
            listening = true;
        }

        private void OnRoofChanged(IntVec3 cell)
        {
            PlacesMayChange();
        }

        private void OnDespawned(Building building)
        {
            autoOrders.Remove(building);
            PlacesMayChange();
            if (building == null || !building.BeingTransportedOnGravship) return;
            Despawns++;
            try
            {
                Gravship taking = Find.CurrentGravship;
                Dictionary<int, int> inFlight = InFlight();
                if (taking == null || inFlight == null || ReferenceEquals(flight, taking)) return;
                flight = taking;
                NoteZone(taking);
                NoteFloors(taking);
                inFlight.Clear();
                MapFacts facts = MapFacts.Read(map);
                foreach (Thing thing in taking.Things)
                {
                    var aboard = thing as Building;
                    if (aboard != null) inFlight[aboard.thingIDNumber] = OriginNow(aboard, facts, aboard == building);
                }
                LastNoted = inFlight.Count;
                LastNotedTick = Find.TickManager.TicksGame;
                LastTaken = 0;
            }
            catch (Exception e)
            {
                LastFailure = e.ToString();
                Log.ErrorOnce("[Weathering] Noting the age of a gravship's buildings at takeoff failed. They count as new after landing: " + e, 0x57580701);
            }
        }

        private void OnSpawned(Building building)
        {
            PlacesMayChange();
            if (building == null || !GravshipPlacementUtility.placingGravship) return;
            Spawns++;
            PlaceZone(building);
            PlaceFloors(building);
            Dictionary<int, int> inFlight = InFlight();
            int origin;
            if (inFlight == null || !inFlight.TryGetValue(building.thingIDNumber, out origin)) return;
            Arrived(building, origin);
            inFlight.Remove(building.thingIDNumber);
            LastTaken++;
            LastTakenTick = Find.TickManager.TicksGame;
        }

        private void NoteZone(Gravship taking)
        {
            try
            {
                GameComponent_WeatheringUpkeep kept = GameComponent_WeatheringUpkeep.Now;
                if (kept == null) return;
                List<IntVec3> carried = kept.ZoneInFlight;
                carried.Clear();
                LastZoneNoted = 0;
                LastZonePlaced = -1;
                if (zone == null || zone.Count == 0) return;
                IntVec3 from = taking.originalPosition;
                Rot4 turned = taking.Rotation;
                var back = new Rot4((4 - turned.AsInt) % 4);
                foreach (IntVec3 key in taking.Foundations.Keys)
                {
                    IntVec3 local = turned == Rot4.North ? key : PrefabUtility.GetAdjustedLocalPosition(key, back);
                    if (zone.Has(from + local)) carried.Add(local);
                }
                for (int i = 0; i < carried.Count; i++) zone.Set(from + carried[i], false);
                LastZoneNoted = carried.Count;
            }
            catch (Exception e)
            {
                LastFailure = e.ToString();
                Log.ErrorOnce("[Weathering] Noting the restore zone on a gravship at takeoff failed. The zone does not go with the ship: " + e, 0x57580704);
            }
        }

        private void PlaceZone(Building building)
        {
            try
            {
                GameComponent_WeatheringUpkeep kept = GameComponent_WeatheringUpkeep.Now;
                if (kept == null || kept.ZoneInFlight.Count == 0) return;
                Gravship landing = Find.CurrentGravship;
                if (landing == null) return;
                Dictionary<Thing, PositionData.Data> placements = landing.ThingPlacements;
                PositionData.Data placed;
                if (placements == null || !placements.TryGetValue(building, out placed)) return;
                IntVec3 root = building.Position - placed.local;
                Rot4 turned = landing.Rotation;
                List<IntVec3> carried = kept.ZoneInFlight;
                RestoreZone here = Zone;
                for (int i = 0; i < carried.Count; i++) here.Set(root + PrefabUtility.GetAdjustedLocalPosition(carried[i], turned), true);
                LastZonePlaced = carried.Count;
                carried.Clear();
            }
            catch (Exception e)
            {
                LastFailure = e.ToString();
                Log.ErrorOnce("[Weathering] Putting down the restore zone of a landing gravship failed. The zone is not on this map: " + e, 0x57580705);
            }
        }

        internal static int LastFloorsNoted = -1, LastFloorsPlaced = -1;

        private void NoteFloors(Gravship taking)
        {
            try
            {
                GameComponent_WeatheringUpkeep kept = GameComponent_WeatheringUpkeep.Now;
                if (kept == null) return;
                List<IntVec3> cells = kept.FloorInFlightCells;
                List<int> ticks = kept.FloorInFlightTicks;
                cells.Clear();
                ticks.Clear();
                LastFloorsNoted = 0;
                LastFloorsPlaced = -1;
                IntVec3 from = taking.originalPosition;
                Rot4 turned = taking.Rotation;
                var back = new Rot4((4 - turned.AsInt) % 4);
                foreach (IntVec3 key in taking.Foundations.Keys)
                {
                    IntVec3 local = turned == Rot4.North ? key : PrefabUtility.GetAdjustedLocalPosition(key, back);
                    IntVec3 cell = from + local;
                    if (!cell.InBounds(map)) continue;
                    cells.Add(local);
                    int tick = floors.TickOf(map.cellIndices.CellToIndex(cell));
                    ticks.Add(tick);
                    if (tick >= 0) LastFloorsNoted++;
                }
            }
            catch (Exception e)
            {
                LastFailure = e.ToString();
                Log.ErrorOnce("[Weathering] Noting the ages of the floors on a gravship at takeoff failed. They count as laid when the ship lands: " + e, 0x57580706);
            }
        }

        private void PlaceFloors(Building building)
        {
            try
            {
                GameComponent_WeatheringUpkeep kept = GameComponent_WeatheringUpkeep.Now;
                if (kept == null || kept.FloorInFlightCells.Count == 0) return;
                Gravship landing = Find.CurrentGravship;
                if (landing == null) return;
                Dictionary<Thing, PositionData.Data> placements = landing.ThingPlacements;
                PositionData.Data placed;
                if (placements == null || !placements.TryGetValue(building, out placed)) return;
                IntVec3 root = building.Position - placed.local;
                Rot4 turned = landing.Rotation;
                List<IntVec3> cells = kept.FloorInFlightCells;
                List<int> ticks = kept.FloorInFlightTicks;
                int size = map.cellIndices.NumGridCells;
                int put = 0;
                for (int i = 0; i < cells.Count && i < ticks.Count; i++)
                {
                    IntVec3 cell = root + PrefabUtility.GetAdjustedLocalPosition(cells[i], turned);
                    if (!cell.InBounds(map)) continue;
                    int tick = ticks[i];
                    floors.Put(map.cellIndices.CellToIndex(cell), LaidFloor(map.terrainGrid.TerrainAt(cell)) ? tick : -1, size);
                    if (tick >= 0) put++;
                }
                LastFloorsPlaced = put;
                cells.Clear();
                ticks.Clear();
            }
            catch (Exception e)
            {
                LastFailure = e.ToString();
                Log.ErrorOnce("[Weathering] Putting down the ages of the floors of a landing gravship failed. They count as laid when the ship landed: " + e, 0x57580707);
            }
        }

        internal static int OriginNow(Building building, MapFacts facts, bool justLeft)
        {
            int tick;
            if (justLeft && MapFacts.ShipOrigin != null && MapFacts.ShipOrigin(building) == ShipLedger.None)
            {
                tick = facts.KnownOrEstimatedTick(building);
                Func<Building, int> restored = MapFacts.RestoredTick;
                int at = restored != null ? restored(building) : -1;
                tick = CleanLedger.Later(tick, at);
                if (tick <= facts.generationTick && at < 0) tick = ShipLedger.Ancient;
                return tick;
            }
            tick = facts.SpawnTick(building);
            return facts.PlacedWithMap(building, tick) ? ShipLedger.Ancient : tick;
        }

        internal void Arrived(Building building, int origin)
        {
            ship.Set(building.thingIDNumber, origin, Find.TickManager.TicksGame);
        }

        internal static MapComponent_WeatheringUpkeep For(Map map)
        {
            if (map == null) return null;
            MapComponent_WeatheringUpkeep known = last;
            if (known != null && known.map == map) return known;
            known = map.GetComponent<MapComponent_WeatheringUpkeep>();
            last = known;
            return known;
        }

        internal static int RestoredTick(Building building)
        {
            MapComponent_WeatheringUpkeep component = For(building.Map);
            return component != null ? component.ledger.TickOf(building.thingIDNumber) : -1;
        }

        internal static int IvyRestoredTick(Building building)
        {
            MapComponent_WeatheringUpkeep component = For(building.Map);
            if (component == null || component.ivyKept.Count == 0 || !component.ivyKept.Has(building.thingIDNumber)) return MapFacts.NotKept;
            return component.ivyKept.TickOf(building.thingIDNumber);
        }

        internal int IvyKeptCount
        {
            get { return ivyKept.Count; }
        }

        internal static Action<Building> Restored;
        internal static Action<Map> EachFrame;

        internal void Restore(Building building)
        {
            int id = building.thingIDNumber;
            if (!Tuning.Current.keepIvy) ivyKept.Remove(id);
            else if (!ivyKept.Has(id)) ivyKept.Set(id, ledger.TickOf(id));
            ledger.Set(id, Find.TickManager.TicksGame);
            Edits.ForgetThing(map, building.thingIDNumber);
            autoOrders.Remove(building);
            autoOrders.Forget(building);
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver != null) driver.Restored(building);
            Action<Building> restored = Restored;
            if (restored != null) restored(building);
        }

        internal bool drivenFromOutside;

        internal static void StepFromOutside(Map map, int now, Predicate<Building> includes)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            if (component == null) return;
            component.drivenFromOutside = true;
            try
            {
                AutoRestore.Step(map, component.zone, component.autoOrders, ref component.autoCursor, now, includes);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Looking for buildings to restore automatically, asked for by another mod (UpdateAutomaticRestoration), failed: " + e, 0x57580905);
            }
        }

        internal static void DrawZoneFromOutside(Map map)
        {
            MapComponent_WeatheringUpkeep component = For(map);
            if (component == null || component.zone == null) return;
            try
            {
                component.zone.DrawNow();
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Drawing the restore zone, asked for by another mod (DrawRestoreZone), failed: " + e, 0x57580906);
            }
        }

        internal static Action<Map> ResetDone;

        internal int ResetAll(bool ownedOnly)
        {
            int now = Find.TickManager.TicksGame;
            int count = 0;
            bool mapOwned = Weatherable.OwnerOf(map) == Owner.Player;
            bool loose = !ownedOnly || mapOwned;
            List<Thing> buildings = map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial);
            for (int i = 0; i < buildings.Count; i++)
            {
                var building = buildings[i] as Building;
                if (building == null || !building.Spawned) continue;
                if (ownedOnly && Weatherable.OwnerOf(building) != Owner.Player) continue;
                ledger.Set(building.thingIDNumber, now);
                ivyKept.Remove(building.thingIDNumber);
                Edits.ForgetThing(map, building.thingIDNumber);
                count++;
            }
            if (loose && Tuning.Current.looseChunks)
            {
                if (!generatedHere && !chunksBound) BindChunks();
                List<Thing> chunks = map.listerThings.ThingsInGroup(ThingRequestGroup.Chunk);
                for (int i = 0; i < chunks.Count; i++)
                {
                    Thing chunk = chunks[i];
                    if (chunk == null || !chunk.Spawned) continue;
                    chunkKnown[chunk.thingIDNumber] = ((long)chunk.spawnedTick << 32) | (uint)now;
                    count++;
                }
            }
            if (loose && Tuning.Current.looseBones)
            {
                List<Thing> corpses = map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse);
                for (int i = 0; i < corpses.Count; i++)
                {
                    Thing corpse = corpses[i];
                    if (corpse == null || !corpse.Spawned) continue;
                    stripped.Set(corpse.thingIDNumber, now);
                    count++;
                }
            }
            if (loose)
            {
                Edits.ClearCells(map);
                int cells = map.cellIndices.NumGridCells;
                for (int index = 0; index < cells; index++)
                {
                    IntVec3 cell = map.cellIndices.IndexToCell(index);
                    TerrainDef foundation = map.terrainGrid.FoundationAt(cell);
                    if (foundation != null && foundation.bridge)
                    {
                        bridges.Set(index, now);
                        count++;
                    }
                    if (LaidFloor(map.terrainGrid.TerrainAt(cell)))
                    {
                        floors.Set(index, now, cells);
                        count++;
                    }
                }
            }
            autoOrders.Clear();
            DesignationManager designations = map.designationManager;
            if (designations != null)
            {
                if (UpkeepDefs.Designation != null) designations.RemoveAllDesignationsOfDef(UpkeepDefs.Designation);
                if (UpkeepDefs.BridgeDesignation != null) designations.RemoveAllDesignationsOfDef(UpkeepDefs.BridgeDesignation);
            }
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver != null) driver.RestoredAll();
            Tuning.Set(Tuning.Current);
            Action<Map> done = ResetDone;
            if (done != null) done(map);
            return count;
        }

        private int useLooked = -1;

        internal void LookAtUse(int now)
        {
            BenchUse.Step(map, ledger, ref useLooked, now);
        }

        public override void MapComponentUpdate()
        {
            if (!chunksBound && !generatedHere)
            {
                try
                {
                    BindChunks();
                }
                catch (Exception e)
                {
                    chunksBound = true;
                    Log.ErrorOnce("[Weathering] Tying the chunks of a loaded map to their record failed. They count from when they are next put down: " + e, 0x57580010);
                }
            }
            try
            {
                if (!drivenFromOutside)
                {
                    int now = Find.TickManager.TicksGame;
                    AutoRestore.Step(map, zone, autoOrders, ref autoCursor, now);
                    AutoRestore.StepCells(map, zone, autoOrders, ref autoCellCursor, now);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Looking for buildings to restore automatically failed: " + e, 0x57580903);
            }
            try
            {
                LookAtPlaces();
            }
            catch (Exception e)
            {
                pasts.Unsettled = false;
                pastLookedTick = Find.TickManager.TicksGame;
                Log.ErrorOnce("[Weathering] Looking at what the cells of a map are failed. A change of place may show at once: " + e, 0x57580910);
            }
            try
            {
                LookAtUse(Find.TickManager.TicksGame);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Looking at the workbenches in use failed: " + e, 0x57580908);
            }
            if (map != Find.CurrentMap) return;
            if (zone != null) zone.Update();
            RestoreGizmo.Keep();
            try
            {
                AutoLook.Keep();
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Setting how the automatic orders look failed. They keep the look they have: " + e, 0x57580912);
            }
            Action<Map> each = EachFrame;
            if (each == null) return;
            try
            {
                each(map);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] The per-frame step of the effects failed: " + e, 0x57580530);
            }
        }

        public override void MapComponentOnGUI()
        {
            if (map != Find.CurrentMap) return;
            RestoreGizmo.Key();
        }

        internal void RestoreCell(IntVec3 cell)
        {
            if (map == null || !cell.InBounds(map)) return;
            int index = map.cellIndices.CellToIndex(cell);
            int now = Find.TickManager.TicksGame;
            bool done = false;
            TerrainDef foundation = map.terrainGrid.FoundationAt(cell);
            if (foundation != null && foundation.bridge)
            {
                bridges.Set(index, now);
                done = true;
            }
            if (LaidFloor(map.terrainGrid.TerrainAt(cell)))
            {
                floors.Set(index, now, map.cellIndices.NumGridCells);
                done = true;
            }
            autoOrders.RemoveCell(index);
            autoOrders.ForgetCell(index);
            if (!done) return;
            Edits.ForgetCell(map, cell);
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver != null) driver.RestoredAt(cell);
        }

        public override void MapRemoved()
        {
            if (last == this) last = null;
            Edits.MapGone(map);
            if (listening && map != null && map.events != null)
            {
                map.events.BuildingDespawned -= OnDespawned;
                map.events.BuildingSpawned -= OnSpawned;
                map.events.TerrainChanged -= OnTerrainChanged;
                map.events.RoofChanged -= OnRoofChanged;
            }
            listening = false;
        }

        private void EndRestoreJobs()
        {
            JobDef def = UpkeepDefs.Job;
            if (def == null) return;
            WorkGiverDef giver = DefDatabase<WorkGiverDef>.GetNamedSilentFail(UpkeepDefs.Name);
            try
            {
                var pawns = new List<Pawn>(map.mapPawns.AllPawnsSpawned);
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn pawn = pawns[i];
                    if (pawn.jobs == null) continue;
                    JobQueue queue = pawn.jobs.jobQueue;
                    if (queue != null)
                    {
                        for (int q = queue.Count - 1; q >= 0; q--)
                            if (queue[q].job != null && queue[q].job.def == def) queue.Extract(queue[q].job);
                    }
                    if (pawn.mindState != null && pawn.mindState.priorityWork != null && pawn.mindState.priorityWork.WorkGiver != null
                        && pawn.mindState.priorityWork.WorkGiver == giver)
                        pawn.mindState.priorityWork.Clear();
                    if (pawn.CurJobDef == def) pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, false, true);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Ending the restore jobs before saving failed. A save made now should not be loaded without the mod: " + e, 0x57580702);
            }
        }

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                EndRestoreJobs();
                var alive = new HashSet<int>();
                List<Thing> buildings = map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial);
                for (int i = 0; i < buildings.Count; i++) alive.Add(buildings[i].thingIDNumber);
                saved = ledger.ToSave(alive);
                savedIvyKept = ivyKept.Count > 0 ? ivyKept.ToSave(alive) : null;
                if (savedIvyKept != null && savedIvyKept.Count == 0) savedIvyKept = null;
                ship.ToSave(alive, out savedOrigins, out savedLandings);
                HashSet<int> lying = null;
                if (bridges.Count > 0)
                {
                    lying = new HashSet<int>();
                    int cells = map.cellIndices.NumGridCells;
                    for (int i = 0; i < cells; i++)
                    {
                        TerrainDef foundation = map.terrainGrid.FoundationAt(i);
                        if (foundation != null && foundation.bridge) lying.Add(i);
                    }
                }
                savedBridges = bridges.ToSave(lying);
                savedFloors = null;
                if (floors.Count > 0)
                {
                    TerrainGrid terrains = map.terrainGrid;
                    savedFloors = floors.ToBytes(i => LaidFloor(terrains.TerrainAt(i)));
                }
                LookBeforeSaving();
                savedPasts = pasts.ToBytes();
                savedChunks = null;
                savedStripped = null;
                if (Tuning.Current.looseChunks)
                {
                    if (!generatedHere && !chunksBound) BindChunks();
                    List<Thing> chunks = map.listerThings.ThingsInGroup(ThingRequestGroup.Chunk);
                    for (int i = 0; i < chunks.Count; i++)
                    {
                        Thing chunk = chunks[i];
                        if (chunk == null || !chunk.Spawned || LooseFacts.ChunkOf(chunk.def) == LooseFacts.Chunk.None) continue;
                        int placed = ChunkPlaced(chunk);
                        if (AgeRule.LooseWithMap(placed, map.generationTick, chunk.thingIDNumber, generatedUpTo)) continue;
                        if (savedChunks == null) savedChunks = new Dictionary<int, int>();
                        savedChunks[map.cellIndices.CellToIndex(chunk.Position)] = placed;
                    }
                }
                if (stripped.Count > 0)
                {
                    var lyingCorpses = new HashSet<int>();
                    List<Thing> corpses = map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse);
                    for (int i = 0; i < corpses.Count; i++) lyingCorpses.Add(corpses[i].thingIDNumber);
                    savedStripped = stripped.ToSave(lyingCorpses);
                    if (savedStripped.Count == 0) savedStripped = null;
                }
            }
            Scribe_Collections.Look(ref saved, "restoredAt", LookMode.Value, LookMode.Value);
            if (Scribe.mode != LoadSaveMode.Saving || savedIvyKept != null) Scribe_Collections.Look(ref savedIvyKept, "ivyKept", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref savedOrigins, "shipOrigin", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref savedLandings, "shipLanded", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref savedBridges, "bridgeLaid", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref generatedUpTo, "generatedUpTo", -1);
            if (Scribe.mode != LoadSaveMode.Saving || savedFloors != null) DataExposeUtility.LookByteArray(ref savedFloors, "floorLaid");
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                if (!floors.FromBytes(savedFloors, map.cellIndices.NumGridCells))
                    Log.ErrorOnce("[Weathering] The ages of the floors in this save do not fit the map. They count from when the map was made.", 0x57580708);
                savedFloors = null;
            }
            if (Scribe.mode != LoadSaveMode.Saving || savedPasts != null) DataExposeUtility.LookByteArray(ref savedPasts, "placePast");
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                if (!pasts.FromBytes(savedPasts, map.cellIndices.NumGridCells))
                    Log.ErrorOnce("[Weathering] The changes of place in this save do not fit the map. The cells count as they are now.", 0x57580911);
                savedPasts = null;
            }
            if (Scribe.mode == LoadSaveMode.Saving) savedPasts = null;
            if (Scribe.mode != LoadSaveMode.Saving || savedChunks != null) Scribe_Collections.Look(ref savedChunks, "chunkPlaced", LookMode.Value, LookMode.Value);
            if (Scribe.mode != LoadSaveMode.Saving || savedStripped != null) Scribe_Collections.Look(ref savedStripped, "corpseStripped", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.LoadingVars || (Scribe.mode == LoadSaveMode.Saving && zone != null)) Zone.ExposeData();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                ledger.Replace(saved);
                ivyKept.Replace(savedIvyKept);
                ship.Replace(savedOrigins, savedLandings);
                bridges.Replace(savedBridges);
                chunkCells.Replace(savedChunks);
                chunkKnown.Clear();
                chunksBound = false;
                stripped.Replace(savedStripped);
            }
            if (Scribe.mode == LoadSaveMode.Saving || Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                saved = null;
                savedIvyKept = null;
                savedOrigins = null;
                savedLandings = null;
                savedBridges = null;
                savedFloors = null;
                savedChunks = null;
                savedStripped = null;
            }
        }
    }
}
