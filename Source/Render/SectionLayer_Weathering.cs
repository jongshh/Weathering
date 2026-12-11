using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Model;
using Weathering.Sources;

namespace Weathering.Render
{
    internal sealed class SectionLayer_Weathering : SectionLayer
    {
        private const float UvEpsilon = 1e-5f;

        internal int quads;
        internal int looseQuads;
        internal int partQuads;
        internal int floorQuads;
        internal int moundQuads;
        internal int objectQuads;
        internal int sootQuads;
        internal int propQuads;
        internal bool waiting;

        internal static bool BakeNow;

        public SectionLayer_Weathering(Section section) : base(section)
        {
            try
            {
                relevantChangeTypes = OverlayMaterials.SectionMask;
            }
            catch (Exception e)
            {
                relevantChangeTypes = 0UL;
                Log.ErrorOnce("[Weathering] The weathering layer of a section could not be set up. It does not follow changes of the map: " + e, 0x57580006);
            }
        }

        public override bool Visible
        {
            get { return Tuning.Current.enabled; }
        }

        private ulong chunkSign;
        private readonly List<Thing> movable = new List<Thing>();
        private ulong movedSign;
        private bool bakedOnce;
        internal bool owed;

        private ulong ChunkSign(Map map)
        {
            ulong hash = 1469598103934665603UL;
            ThingGrid things = map.thingGrid;
            foreach (IntVec3 cell in section.CellRect)
            {
                List<Thing> here = things.ThingsListAtFast(cell);
                for (int i = 0; i < here.Count; i++)
                {
                    Thing thing = here[i];
                    if (thing is Building || LooseFacts.ChunkOf(thing.def) == LooseFacts.Chunk.None) continue;
                    hash = (hash ^ (uint)thing.thingIDNumber) * 1099511628211UL;
                    hash = (hash ^ (uint)map.cellIndices.CellToIndex(cell)) * 1099511628211UL;
                    hash = (hash ^ (uint)thing.spawnedTick) * 1099511628211UL;
                }
            }
            return hash;
        }

        private bool OnlyOtherThings()
        {
            if (owed || !bakedOnce || printsItself) return false;
            bool chunks = Tuning.Current.looseChunks;
            if (!chunks && movable.Count == 0) return false;
            ulong why = section.dirtyFlags;
            if (why == 0UL || (why & OverlayMaterials.SectionMask) != 0UL) return false;
            Map map = Map;
            if (map == null) return false;
            if (chunks && ChunkSign(map) != chunkSign) return false;
            return movable.Count == 0 || MovedSign(map) == movedSign;
        }

        private static ulong Fold(ulong sign, ulong printed, int id)
        {
            sign = (sign ^ (uint)id) * 1099511628211UL;
            return (sign ^ printed) * 1099511628211UL;
        }

        private ulong MovedSign(Map map)
        {
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null) return ~movedSign;
            ulong sign = PrintCapture.SignStart;
            Meter.Begin(Meter.Bake);
            try
            {
                for (int i = 0; i < movable.Count; i++)
                {
                    Thing thing = movable[i];
                    if (thing == null || thing.Destroyed || !thing.Spawned || thing.Map != map) return ~movedSign;
                    sign = Fold(sign, driver.Capture.PrintedSign(section, thing), thing.thingIDNumber);
                }
            }
            finally
            {
                Meter.End(Meter.Bake);
            }
            return sign;
        }

        public override void Regenerate()
        {
            try
            {
                if (OnlyOtherThings())
                {
                    Dirty = false;
                    return;
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Looking at the chunks and the moved things of a section failed. The section is baked instead: " + e, 0x57580008);
            }
            if (MapDrawLayer_WeatheringDriver.Budgeted && !BakeNow && (Meter.BakeBudgetSpent || Meter.Reserved))
            {
                MapDrawLayer_WeatheringDriver later = MapDrawLayer_WeatheringDriver.For(Map);
                if (later != null)
                {
                    CellRect cells = section.CellRect;
                    later.PutOff(new IntVec3(cells.minX, 0, cells.minZ));
                    owed = true;
                    Meter.NoteDeferred();
                    Dirty = false;
                    return;
                }
            }
            Meter.Begin(Meter.Bake);
            try
            {
                Bake();
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Baking a section failed: " + e, 0x57580001);
                ClearSubMeshes(MeshParts.All);
            }
            Meter.End(Meter.Bake);
            Dirty = false;
        }

        private void Bake()
        {
            ClearSubMeshes(MeshParts.All);
            quads = 0;
            looseQuads = 0;
            partQuads = 0;
            floorQuads = 0;
            moundQuads = 0;
            objectQuads = 0;
            sootQuads = 0;
            propQuads = 0;
            waiting = false;
            if (!Tuning.Current.enabled) return;

            Map map = Map;
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null) return;
            driver.Realtime.Changed();
            printsItself = false;
            movable.Clear();
            movedSign = PrintCapture.SignStart;
            bool chunks = Tuning.Current.looseChunks;
            BakeStamps(map, driver);
            relevantChangeTypes = printsItself || chunks || movable.Count > 0 ? OverlayMaterials.SectionMask | (ulong)RimWorld.MapMeshFlagDefOf.Things : OverlayMaterials.SectionMask;
            chunkSign = chunks ? ChunkSign(map) : 0UL;
            bakedOnce = true;
            owed = false;
            if (driver.ThingsHidden) ShowThings(false);
            long lap = Meter.LapStart();
            FinalizeChanged();
            Meter.Lap(Meter.PartFinalize, lap);
        }

        internal void ShowThings(bool show)
        {
            Material walls = StampPrinter.Material, floors = StampPrinter.FloorMaterial;
            for (int i = 0; i < subMeshes.Count; i++)
            {
                LayerSubMesh sub = subMeshes[i];
                if (sub.material != walls && sub.material != floors) sub.disabled = !show;
            }
        }

        internal void StampColours(List<Color32> into)
        {
            Material walls = StampPrinter.Material, floors = StampPrinter.FloorMaterial;
            for (int i = 0; i < subMeshes.Count; i++)
                if (subMeshes[i].material != null && (subMeshes[i].material == walls || subMeshes[i].material == floors)) into.AddRange(subMeshes[i].colors);
        }

        private Dictionary<LayerSubMesh, ulong> finalized;
        internal int kept;

        private void FinalizeChanged()
        {
            kept = 0;
            if (finalized == null) finalized = new Dictionary<LayerSubMesh, ulong>();
            for (int i = 0; i < subMeshes.Count; i++)
            {
                LayerSubMesh sub = subMeshes[i];
                if (sub.verts.Count == 0) continue;
                ulong now = ContentOf(sub);
                ulong before;
                if (finalized.TryGetValue(sub, out before) && before == now)
                {
                    sub.finalized = true;
                    kept++;
                    continue;
                }
                sub.FinalizeMesh(MeshParts.All);
                finalized[sub] = now;
            }
        }

        private static ulong ContentOf(LayerSubMesh sub)
        {
            ulong hash = 1469598103934665603UL;
            List<Vector3> verts = sub.verts, uvs = sub.uvs;
            List<Color32> colors = sub.colors;
            int count = verts.Count;
            hash = (hash ^ (uint)count) * 1099511628211UL;
            hash = (hash ^ (uint)sub.tris.Count) * 1099511628211UL;
            bool withUvs = uvs.Count == count, withColors = colors.Count == count;
            for (int i = 0; i < count; i++)
            {
                Vector3 v = verts[i];
                hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(v.x)) * 1099511628211UL;
                hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(v.y)) * 1099511628211UL;
                hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(v.z)) * 1099511628211UL;
                if (withUvs)
                {
                    Vector3 uv = uvs[i];
                    hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(uv.x)) * 1099511628211UL;
                    hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(uv.y)) * 1099511628211UL;
                }
                if (withColors)
                {
                    Color32 c = colors[i];
                    hash = (hash ^ (uint)(c.r | (c.g << 8) | (c.b << 16) | (c.a << 24))) * 1099511628211UL;
                }
            }
            return hash;
        }

        private static readonly List<Building> walls = new List<Building>();
        private static readonly List<Amounts> wallAmounts = new List<Amounts>();
        private static readonly List<int> wallSides = new List<int>();
        private static readonly List<bool> wallDone = new List<bool>();
        private static readonly List<bool> wallSplit = new List<bool>();
        private static int[] gridSource = new int[0], gridNearest = new int[0], gridDistance = new int[0], gridQueue = new int[0];
        private static readonly List<SootSource> sootSources = new List<SootSource>();

        private void BakeStamps(Map map, MapDrawLayer_WeatheringDriver driver)
        {
            Material material = StampPrinter.Material;
            if (material == null) return;
            long lap = Meter.LapStart();
            LayerSubMesh stamps = GetSubMesh(material);
            Material floorMaterial = StampPrinter.FloorMaterial;
            LayerSubMesh floorStamps = null;

            MapDrawLayer_WeatheringDriver.Moment moment = driver.Now();
            float wetness, warmth, dryness;
            WeatheringModel.ClimateOf(moment.facts, out wetness, out warmth, out dryness);
            StampPrinter.Climate(wetness, warmth, dryness);
            bool forced = WeatheringModel.Forced.HasValue;
            EdificeGrid edifices = map.edificeGrid;
            FogGrid fog = map.fogGrid;

            CellRect own = section.CellRect;
            CellRect around = own.ExpandedBy(FloorRule.Radius).ClipInsideMap(map);
            int width = around.Width, height = around.Height;
            if (gridSource.Length < width * height)
            {
                gridSource = new int[width * height];
                gridNearest = new int[width * height];
                gridDistance = new int[width * height];
                gridQueue = new int[width * height];
            }
            walls.Clear();
            wallAmounts.Clear();
            wallSides.Clear();
            wallDone.Clear();
            wallSplit.Clear();
            for (int z = around.minZ; z <= around.maxZ; z++)
            {
                for (int x = around.minX; x <= around.maxX; x++)
                {
                    var cell = new IntVec3(x, 0, z);
                    int index = (z - around.minZ) * width + (x - around.minX);
                    gridSource[index] = -1;
                    Building building = edifices[cell];
                    if (building == null || building.Position != cell) continue;
                    if (!Weatherable.Is(building) || fog.IsFogged(cell)) continue;
                    if (!Weatherable.TilesKnown(building))
                    {
                        waiting = true;
                        continue;
                    }
                    if (!Weatherable.Stamped(building)) continue;
                    gridSource[index] = walls.Count;
                    walls.Add(building);
                    wallSplit.Add(false);
                    for (int p = 0; p < Places.Count; p++)
                    {
                        wallAmounts.Add(default(Amounts));
                        wallSides.Add(0);
                        wallDone.Add(false);
                    }
                }
            }
            lap = Meter.Lap(Meter.PartScan, lap);
            sootSources.Clear();
            SootFacts.Collect(map, own.ExpandedBy(Mathf.CeilToInt(SootRule.MaxDistance)), moment.facts, sootSources);

            lap = Meter.Lap(Meter.PartSoot, lap);
            ThingGrid things = map.thingGrid;
            bool looseChunks = Tuning.Current.looseChunks;
            foreach (IntVec3 cell in own)
            {
                if (fog.IsFogged(cell)) continue;
                List<Thing> here = things.ThingsListAtFast(cell);
                for (int i = 0; i < here.Count; i++)
                {
                    var building = here[i] as Building;
                    if (building == null)
                    {
                        if (looseChunks) BakeChunk(here[i], cell, map, driver, moment);
                        continue;
                    }
                    if (building.Position != cell) continue;
                    emitMarks.Clear();
                    emitNoted = false;
                    try
                    {
                        if (!Weatherable.IsObject(building)) continue;
                        bool burned = driver.Memory.NoteBurning(building.thingIDNumber, moment.epoch, moment.stamp, BuildingState.Burning(building));
                        Place place = Weatherable.PlaceOf(map, cell);
                        Amounts amounts = WeatheringModel.AmountsFor(building, place, moment.facts, moment.epochTick);
                        amounts.soot = WeatheringModel.SootFor(building, cell, sootSources, moment.facts, moment.epochTick, burned);
                        int sides = Weatherable.ObjectSides(building);
                        if (!forced) amounts = driver.Memory.Settle(Places.Key(building.thingIDNumber, place), moment.epoch, moment.stamp, amounts, sides, BuildingState.Health(building), out sides);
                        if (sides == 0) amounts = new Amounts(0, 0, amounts.soot, 0);
                        else amounts = WeatheringModel.Weathered(amounts, moment.weather, place);
                        driver.Mark(building.thingIDNumber, amounts.Visible);
                        if (!amounts.Visible) continue;
                        EmitOutline(building, amounts, driver);
                    }
                    catch (Exception e)
                    {
                        TakeBack();
                        Log.ErrorOnce("[Weathering] Baking the weathering of " + building.def.defName + " failed. It is left out; the rest of the section is not affected: " + e,
                            0x575B0000 + building.def.shortHash);
                    }
                }
            }
            lap = Meter.Lap(Meter.PartObjects, lap);
            bool anyWalls = walls.Count > 0;

            for (int w = 0; w < walls.Count; w++)
            {
                Building building = walls[w];
                if (!own.Contains(building.Position)) continue;
                int sooted = WallSoot(stamps, building, map, fog, driver, moment);
                quads += sooted;
                sootQuads += sooted;
                bool shows = sooted > 0;
                Split(w);
                byte ivied = 255;
                bool anySide = false;
                for (int p = 0; p < Places.Count; p++)
                {
                    if ((wallSides[w * Places.Count + p] & 15) == 0) continue;
                    anySide = true;
                    Amounts amounts;
                    int sides;
                    Resolve(w, (Place)p, driver, moment, forced, out amounts, out sides);
                    if ((sides & 15) == 0 || !amounts.Visible)
                    {
                        ivied = 0;
                        continue;
                    }
                    shows = true;
                    quads += StampPrinter.Print(stamps, building, amounts, sides & 15);
                    if (amounts.ivy < ivied) ivied = amounts.ivy;
                    int floorSides = (sides >> 4) & (sides & 15);
                    if (floorSides == 0 || floorMaterial == null) continue;
                    if (floorStamps == null) floorStamps = GetSubMesh(floorMaterial);
                    int printed = StampPrinter.PrintSkirt(floorStamps, building, amounts, floorSides);
                    quads += printed;
                    floorQuads += printed;
                }
                if (Tuning.Current.ivy)
                {
                    if (!anySide) ivied = NeighbourIvy(building, around, width, driver, moment, forced);
                    if (ivied > 0) quads += StampPrinter.PrintCover(stamps, building, ivied);
                }
                driver.Mark(building.thingIDNumber, shows);
            }

            lap = Meter.Lap(Meter.PartWalls, lap);
            bool stamping = floorMaterial != null;
            if (anyWalls && stamping) FloorRule.Nearest(gridSource, width, height, gridNearest, gridDistance, gridQueue);
            else anyWalls = false;
            RoofGrid roofs = map.roofGrid;
            TerrainGrid terrains = map.terrainGrid;
            CellIndices indices = map.cellIndices;
            bool anyMarked = driver.MarkedCells.Count > 0;
            foreach (IntVec3 cell in own)
            {
                int index = (cell.z - around.minZ) * width + (cell.x - around.minX);
                int w = anyWalls ? gridNearest[index] : -1;
                int distance = anyWalls ? gridDistance[index] : -1;
                bool nearWall = w >= 0 && distance >= 1;
                TerrainDef terrain = terrains.TerrainAt(cell);
                bool bridge = terrain != null && terrain.bridge;
                TerrainDef foundation = terrains.FoundationAt(cell);
                bool founded = foundation != null && foundation.bridge;
                if (!bridge && !founded)
                {
                    if (anyMarked) driver.MarkCell(indices.CellToIndex(cell), false);
                    if (!nearWall) continue;
                }
                Place at = Place.Sky;
                Amounts self = default(Amounts);
                bool shows = false;
                if ((bridge || founded) && !fog.IsFogged(cell))
                {
                    at = roofs.Roofed(cell) ? Place.Indoor : Place.Sky;
                    self = FloorRule.Amount(WeatheringModel.Weathered(WeatheringModel.AmountsForBridge(map, cell, at, moment.facts, moment.epochTick), moment.weather, at), 1);
                    if (founded && self.Visible)
                    {
                        try
                        {
                            shows = EmitProps(map, terrains, cell, foundation, self);
                        }
                        catch (Exception e)
                        {
                            Log.ErrorOnce("[Weathering] Baking the weathering of the picture under a bridge (" + foundation.defName + ") failed. It is left out: " + e,
                                0x575C0000 + foundation.shortHash);
                        }
                    }
                }
                if (!stamping || !Weatherable.IsOpenFloor(map, cell))
                {
                    if (founded) driver.MarkCell(indices.CellToIndex(cell), shows);
                    continue;
                }
                if (bridge)
                {
                    Amounts show = self;
                    if (nearWall)
                    {
                        Amounts from;
                        int fromSides;
                        Resolve(w, at, driver, moment, forced, out from, out fromSides);
                        Amounts near = from.Visible ? FloorRule.Amount(from, distance) : default(Amounts);
                        if (near.moss > show.moss) show.moss = near.moss;
                        if (near.grime > show.grime) show.grime = near.grime;
                        if (near.dust > show.dust) show.dust = near.dust;
                    }
                    if (founded) driver.MarkCell(indices.CellToIndex(cell), shows || self.Visible);
                    if (!show.Visible) continue;
                    if (floorStamps == null) floorStamps = GetSubMesh(floorMaterial);
                    int laid = StampPrinter.PrintFloor(floorStamps, cell, show, Weatherable.OpenFloorSides(map, cell));
                    quads += laid;
                    floorQuads += laid;
                    continue;
                }
                if (founded) driver.MarkCell(indices.CellToIndex(cell), shows);
                Amounts wall;
                int sides;
                Resolve(w, roofs.Roofed(cell) ? Place.Indoor : Place.Sky, driver, moment, forced, out wall, out sides);
                if (!wall.Visible) continue;
                Amounts take = FloorRule.Amount(wall, distance);
                if (!take.Visible) continue;
                if (floorStamps == null) floorStamps = GetSubMesh(floorMaterial);
                int printed = StampPrinter.PrintFloor(floorStamps, cell, take, Weatherable.OpenFloorSides(map, cell));
                quads += printed;
                floorQuads += printed;
            }
            Meter.Lap(Meter.PartFloors, lap);
        }

        private static int WallSoot(LayerSubMesh stamps, Building wall, Map map, FogGrid fog, MapDrawLayer_WeatheringDriver driver, MapDrawLayer_WeatheringDriver.Moment moment)
        {
            bool burned = driver.Memory.NoteBurning(wall.thingIDNumber, moment.epoch, moment.stamp, BuildingState.Burning(wall));
            if (!burned && sootSources.Count == 0 && !WeatheringModel.Forced.HasValue) return 0;
            int exposed = Weatherable.ExposedSides(wall);
            if (exposed == 0) return 0;
            int printed = 0;
            IntVec3 cell = wall.Position;
            for (int side = 0; side < 4; side++)
            {
                if ((exposed & (1 << side)) == 0) continue;
                IntVec3 front = cell + GenAdj.CardinalDirections[side];
                if (!front.InBounds(map) || fog.IsFogged(front)) continue;
                byte soot = WeatheringModel.SootFor(wall, front, sootSources, moment.facts, moment.epochTick, burned, side + 1);
                if (soot >= Channel.MinVisible) printed += StampPrinter.PrintSoot(stamps, wall, side, soot);
            }
            return printed;
        }

        private static byte NeighbourIvy(Building wall, CellRect around, int width, MapDrawLayer_WeatheringDriver driver, MapDrawLayer_WeatheringDriver.Moment moment, bool forced)
        {
            byte most = 0;
            IntVec3 cell = wall.Position;
            for (int side = 0; side < 4; side++)
            {
                IntVec3 next = cell + GenAdj.CardinalDirections[side];
                if (!around.Contains(next)) continue;
                int n = gridSource[(next.z - around.minZ) * width + (next.x - around.minX)];
                if (n < 0) continue;
                Split(n);
                byte least = 255;
                bool any = false;
                for (int p = 0; p < Places.Count; p++)
                {
                    if ((wallSides[n * Places.Count + p] & 15) == 0) continue;
                    any = true;
                    Amounts amounts;
                    int sides;
                    Resolve(n, (Place)p, driver, moment, forced, out amounts, out sides);
                    byte here = (sides & 15) != 0 && amounts.Visible ? amounts.ivy : (byte)0;
                    if (here < least) least = here;
                }
                if (any && least > most) most = least;
            }
            return most;
        }

        private static void Split(int w)
        {
            if (wallSplit[w]) return;
            int sky, soil, indoor;
            Weatherable.SidesByPlace(walls[w], Weatherable.ExposedSides(walls[w]), out sky, out soil, out indoor);
            wallSides[w * Places.Count + (int)Place.Sky] = sky;
            wallSides[w * Places.Count + (int)Place.IndoorSoil] = soil;
            wallSides[w * Places.Count + (int)Place.Indoor] = indoor;
            wallSplit[w] = true;
        }

        private static void Resolve(int w, Place place, MapDrawLayer_WeatheringDriver driver, MapDrawLayer_WeatheringDriver.Moment moment, bool forced, out Amounts amounts, out int sides)
        {
            int slot = w * Places.Count + (int)place;
            if (wallDone[slot])
            {
                amounts = wallAmounts[slot];
                sides = wallSides[slot];
                return;
            }
            Building building = walls[w];
            Split(w);
            amounts = WeatheringModel.AmountsFor(building, place, moment.facts, moment.epochTick);
            sides = wallSides[slot];
            sides |= Weatherable.FloorSides(building, sides) << 4;
            if (!forced) amounts = driver.Memory.Settle(Places.Key(building.thingIDNumber, place), moment.epoch, moment.stamp, amounts, sides, BuildingState.Health(building), out sides);
            amounts = WeatheringModel.Weathered(amounts, moment.weather, place);
            wallAmounts[slot] = amounts;
            wallSides[slot] = sides;
            wallDone[slot] = true;
        }

        private bool EmitProps(Map map, TerrainGrid terrains, IntVec3 cell, TerrainDef foundation, Amounts amounts)
        {
            Material main = Weatherable.BridgeProps(map, terrains, cell, foundation);
            if (main == null) return false;
            var source = main.mainTexture as Texture2D;
            if (source == null) return false;
            MapCache.Entry entry = MapCache.GetPacked(source, AtlasLayout.Single, Mathf.Sqrt(source.width * (float)source.height));
            if (entry.state != MapCache.State.Ready)
            {
                if (entry.state == MapCache.State.Failed) return false;
                waiting = true;
                return true;
            }
            LayerSubMesh target = GetSubMesh(entry.material);
            float y = AltitudeLayer.TerrainScatter.AltitudeFor() + OverlayMaterials.YOffset;
            var color = new Color32(OverlayMaterials.Growth(amounts), amounts.grime, 0, 0);
            float dusty = OverlayMaterials.DustShift(amounts);
            int first = target.verts.Count;
            target.verts.Add(new Vector3(cell.x, y, cell.z - 1));
            target.verts.Add(new Vector3(cell.x, y, cell.z));
            target.verts.Add(new Vector3(cell.x + 1, y, cell.z));
            target.verts.Add(new Vector3(cell.x + 1, y, cell.z - 1));
            float u0 = entry.uMin, u1 = entry.uMin + entry.uSize, v0 = entry.vMin + dusty, v1 = entry.vMin + entry.vSize + dusty;
            target.uvs.Add(new Vector3(u0, v0, 0f));
            target.uvs.Add(new Vector3(u0, v1, 0f));
            target.uvs.Add(new Vector3(u1, v1, 0f));
            target.uvs.Add(new Vector3(u1, v0, 0f));
            for (int k = 0; k < 4; k++) target.colors.Add(color);
            target.tris.Add(first);
            target.tris.Add(first + 1);
            target.tris.Add(first + 2);
            target.tris.Add(first);
            target.tris.Add(first + 2);
            target.tris.Add(first + 3);
            quads++;
            propQuads++;
            return true;
        }

        private struct Mark
        {
            public LayerSubMesh target;
            public int verts, uvs, colors, tris;
        }

        private readonly List<Mark> emitMarks = new List<Mark>();
        private int emitQuads, emitObjectQuads, emitMoundQuads;
        private bool emitNoted;

        private void Note(LayerSubMesh target)
        {
            if (!emitNoted)
            {
                emitNoted = true;
                emitQuads = quads;
                emitObjectQuads = objectQuads;
                emitMoundQuads = moundQuads;
            }
            for (int i = 0; i < emitMarks.Count; i++)
                if (emitMarks[i].target == target) return;
            emitMarks.Add(new Mark { target = target, verts = target.verts.Count, uvs = target.uvs.Count, colors = target.colors.Count, tris = target.tris.Count });
        }

        private void TakeBack()
        {
            for (int i = 0; i < emitMarks.Count; i++)
            {
                Mark mark = emitMarks[i];
                LayerSubMesh target = mark.target;
                target.verts.RemoveRange(mark.verts, target.verts.Count - mark.verts);
                target.uvs.RemoveRange(mark.uvs, target.uvs.Count - mark.uvs);
                target.colors.RemoveRange(mark.colors, target.colors.Count - mark.colors);
                target.tris.RemoveRange(mark.tris, target.tris.Count - mark.tris);
            }
            emitMarks.Clear();
            if (emitNoted)
            {
                quads = emitQuads;
                objectQuads = emitObjectQuads;
                moundQuads = emitMoundQuads;
            }
            emitNoted = false;
        }

        private bool printsItself;
        private readonly HashSet<Texture2D> notOwn = new HashSet<Texture2D>();
        internal static Action<Building, Texture2D> FollowedSink;

        private static void UvRange(LayerSubMesh mesh, int v, out float uMin, out float uMax, out float vMin, out float vMax)
        {
            uMin = float.MaxValue;
            uMax = float.MinValue;
            vMin = float.MaxValue;
            vMax = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                Vector3 uv = mesh.uvs[v + k];
                if (uv.x < uMin) uMin = uv.x;
                if (uv.x > uMax) uMax = uv.x;
                if (uv.y < vMin) vMin = uv.y;
                if (uv.y > vMax) vMax = uv.y;
            }
        }

        private static Texture2D PictureOf(Texture2D texture, bool page, float uMin, float uMax, float vMin, float vMax)
        {
            if (page) return PrintFacts.PictureOn(texture, uMin, uMax, vMin, vMax);
            return UvBake.Spans(uMin, uMax, 0f, 1f) && UvBake.Spans(vMin, vMax, 0f, 1f) ? texture : null;
        }

        private static readonly Vector3[] moundCorner = new Vector3[4];
        private static readonly Vector2[] moundUv = new Vector2[4];

        private void EmitMounds(Thing thing, Amounts amounts, MapCache.Entry entry)
        {
            if (entry.foot == null || amounts.dust == 0) return;
            ThingDef def = thing.def;
            if (def.altitudeLayer < AltitudeLayer.Building || (def.building != null && def.building.isAttachment)) return;
            Vector3 corner = default(Vector3), right = default(Vector3), up = default(Vector3);
            int found = 0;
            for (int k = 0; k < 4; k++)
            {
                bool low = moundUv[k].y < 0.5f, left = moundUv[k].x < 0.5f;
                if (left && low) { corner = moundCorner[k]; found |= 1; }
                else if (!left && low) { right = moundCorner[k]; found |= 2; }
                else if (left) { up = moundCorner[k]; found |= 4; }
            }
            if (found != 7) return;
            Material floorMaterial = StampPrinter.FloorMaterial;
            if (floorMaterial == null) return;
            LayerSubMesh floor = GetSubMesh(floorMaterial);
            Note(floor);
            IntVec3 cell = thing.Position;
            int laid = StampPrinter.PrintMounds(floor, corner, right - corner, up - corner, entry.foot, amounts.dust, FloorRule.CellSeed(cell.x, cell.z));
            quads += laid;
            moundQuads += laid;
        }

        private struct Followed
        {
            public Texture texture;
            public float uMin, uMax, vMin, vMax;
            public MapCache.Entry entry;
        }

        private readonly List<Followed> followed = new List<Followed>();

        private int FollowedBy(Texture texture, float uMin, float uMax, float vMin, float vMax)
        {
            for (int i = 0; i < followed.Count; i++)
            {
                Followed f = followed[i];
                if (f.texture != texture) continue;
                float su = (f.uMax - f.uMin) * 0.02f, sv = (f.vMax - f.vMin) * 0.02f;
                if (uMin >= f.uMin - su && uMax <= f.uMax + su && vMin >= f.vMin - sv && vMax <= f.vMax + sv) return i;
            }
            return -1;
        }

        private void EmitPart(LayerSubMesh from, int v, bool plainTris, Followed of, Color32 color, float dusty)
        {
            float uSize = of.uMax - of.uMin, vSize = of.vMax - of.vMin;
            if (!(uSize > UvEpsilon) || !(vSize > UvEpsilon)) return;
            MapCache.Entry entry = of.entry;
            LayerSubMesh target = GetSubMesh(entry.material);
            Note(target);
            float yOffset = OverlayMaterials.YOffset;
            int first = target.verts.Count;
            for (int k = 0; k < 4; k++)
            {
                Vector3 position = from.verts[v + k];
                Vector3 uv = from.uvs[v + k];
                position.y += yOffset;
                target.verts.Add(position);
                target.uvs.Add(new Vector3(entry.uMin + Mathf.Clamp01((uv.x - of.uMin) / uSize) * entry.uSize,
                    entry.vMin + Mathf.Clamp01((uv.y - of.vMin) / vSize) * entry.vSize + dusty, 0f));
                target.colors.Add(color);
            }
            if (plainTris)
            {
                int at = v / 4 * 6;
                for (int t = 0; t < 6; t++) target.tris.Add(first + from.tris[at + t] - v);
            }
            else
            {
                target.tris.Add(first);
                target.tris.Add(first + 1);
                target.tris.Add(first + 2);
                target.tris.Add(first);
                target.tris.Add(first + 2);
                target.tris.Add(first + 3);
            }
            quads++;
            objectQuads++;
            partQuads++;
        }

        private void EmitParts(List<LayerSubMesh> parts, Color32 color, float dusty)
        {
            for (int m = 0; m < parts.Count; m++)
            {
                LayerSubMesh from = parts[m];
                int count = from.verts.Count;
                if (count == 0 || count % 4 != 0 || from.uvs.Count != count) continue;
                Texture texture = from.material != null ? from.material.mainTexture : null;
                if (texture == null) continue;
                bool plainTris = from.tris.Count == count / 4 * 6;
                for (int v = 0; v + 3 < count; v += 4)
                {
                    float uMin, uMax, vMin, vMax;
                    UvRange(from, v, out uMin, out uMax, out vMin, out vMax);
                    if (uMax - uMin <= UvEpsilon || vMax - vMin <= UvEpsilon) continue;
                    int of = FollowedBy(texture, uMin, uMax, vMin, vMax);
                    if (of >= 0) EmitPart(from, v, plainTris, followed[of], color, dusty);
                }
            }
        }

        private void EmitPrinted(Building building, Amounts amounts, MapDrawLayer_WeatheringDriver driver)
        {
            notOwn.Clear();
            List<LayerSubMesh> others = driver.Capture.Others(section, building);
            for (int m = 0; m < others.Count; m++)
            {
                LayerSubMesh other = others[m];
                int count = other.verts.Count;
                if (count == 0 || count % 4 != 0 || other.uvs.Count != count) continue;
                var texture = other.material != null ? other.material.mainTexture as Texture2D : null;
                if (texture == null) continue;
                bool page = PrintFacts.IsPage(texture);
                for (int v = 0; v + 3 < count; v += 4)
                {
                    float uMin, uMax, vMin, vMax;
                    UvRange(other, v, out uMin, out uMax, out vMin, out vMax);
                    Texture2D picture = PictureOf(texture, page, uMin, uMax, vMin, vMax);
                    if (picture != null) notOwn.Add(picture);
                }
            }

            List<LayerSubMesh> captured = driver.Capture.CaptureOwn(section, building);
            float yOffset = OverlayMaterials.YOffset;
            var color = new Color32(OverlayMaterials.Growth(amounts), amounts.grime, amounts.rust, amounts.soot);
            float dusty = OverlayMaterials.DustShift(amounts) + OverlayMaterials.LookShift(building.def);
            followed.Clear();
            partsLeft.Clear();
            for (int m = 0; m < captured.Count; m++)
            {
                LayerSubMesh from = captured[m];
                int count = from.verts.Count;
                if (count == 0 || count % 4 != 0 || from.uvs.Count != count) continue;
                var texture = from.material != null ? from.material.mainTexture as Texture2D : null;
                if (texture == null) continue;
                bool page = PrintFacts.IsPage(texture);
                bool plainTris = from.tris.Count == count / 4 * 6;
                for (int v = 0; v + 3 < count; v += 4)
                {
                    float uMin, uMax, vMin, vMax;
                    UvRange(from, v, out uMin, out uMax, out vMin, out vMax);
                    Texture2D picture = PictureOf(texture, page, uMin, uMax, vMin, vMax);
                    if (picture == null)
                    {
                        partsLeft.Add(m);
                        partsLeft.Add(v);
                        continue;
                    }
                    if (notOwn.Contains(picture)) continue;
                    if (uMax - uMin <= UvEpsilon || vMax - vMin <= UvEpsilon) continue;

                    Vector3 a = from.verts[v], b = from.verts[v + 1], c = from.verts[v + 2];
                    float area = new Vector2(b.x - a.x, b.z - a.z).magnitude * new Vector2(c.x - b.x, c.z - b.z).magnitude;
                    if (!(area > 0.01f)) continue;
                    float pixelsPerCell = Mathf.Sqrt(picture.width * (float)picture.height / area);
                    MapCache.Entry entry = MapCache.GetPacked(picture, AtlasLayout.Single, pixelsPerCell);
                    if (entry.state != MapCache.State.Ready)
                    {
                        if (entry.state != MapCache.State.Failed) waiting = true;
                        continue;
                    }

                    LayerSubMesh target = GetSubMesh(entry.material);
                    Note(target);
                    Action<Building, Texture2D> sink = FollowedSink;
                    if (sink != null) sink(building, picture);
                    if (FollowedBy(texture, uMin, uMax, vMin, vMax) < 0)
                        followed.Add(new Followed { texture = texture, uMin = uMin, uMax = uMax, vMin = vMin, vMax = vMax, entry = entry });
                    int first = target.verts.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 position = from.verts[v + k];
                        Vector3 uv = from.uvs[v + k];
                        moundCorner[k] = position;
                        moundUv[k] = new Vector2((uv.x - uMin) / (uMax - uMin), (uv.y - vMin) / (vMax - vMin));
                        position.y += yOffset;
                        target.verts.Add(position);
                        target.uvs.Add(new Vector3(entry.uMin + (uv.x - uMin) / (uMax - uMin) * entry.uSize,
                            entry.vMin + (uv.y - vMin) / (vMax - vMin) * entry.vSize + dusty, 0f));
                        target.colors.Add(color);
                    }
                    EmitMounds(building, amounts, entry);
                    if (plainTris)
                    {
                        int at = v / 4 * 6;
                        for (int t = 0; t < 6; t++) target.tris.Add(first + from.tris[at + t] - v);
                    }
                    else
                    {
                        target.tris.Add(first);
                        target.tris.Add(first + 1);
                        target.tris.Add(first + 2);
                        target.tris.Add(first);
                        target.tris.Add(first + 2);
                        target.tris.Add(first + 3);
                    }
                    quads++;
                    objectQuads++;
                }
            }
            for (int i = 0; i + 1 < partsLeft.Count && followed.Count > 0; i += 2)
            {
                LayerSubMesh from = captured[partsLeft[i]];
                int v = partsLeft[i + 1];
                float uMin, uMax, vMin, vMax;
                UvRange(from, v, out uMin, out uMax, out vMin, out vMax);
                if (uMax - uMin <= UvEpsilon || vMax - vMin <= UvEpsilon) continue;
                int of = FollowedBy(from.material.mainTexture, uMin, uMax, vMin, vMax);
                if (of >= 0) EmitPart(from, v, from.tris.Count == from.verts.Count / 4 * 6, followed[of], color, dusty);
            }
        }

        private readonly List<int> partsLeft = new List<int>();

        private void BakeChunk(Thing thing, IntVec3 cell, Map map, MapDrawLayer_WeatheringDriver driver, MapDrawLayer_WeatheringDriver.Moment moment)
        {
            LooseFacts.Chunk kind = LooseFacts.ChunkOf(thing.def);
            if (kind == LooseFacts.Chunk.None) return;
            emitMarks.Clear();
            emitNoted = false;
            try
            {
                Place place = Weatherable.PlaceOf(map, cell);
                Amounts amounts = WeatheringModel.AmountsForLoose(thing.def, kind == LooseFacts.Chunk.Stone ? MaterialKind.Stone : MaterialKind.RustingMetal,
                    map, cell, place, moment.facts, moment.epochTick, LooseFacts.PlacedOf(thing, moment.facts));
                amounts = WeatheringModel.Weathered(amounts, moment.weather, place);
                amounts.soot = 0;
                if (!amounts.Visible) return;
                int before = objectQuads;
                EmitOutline(thing, amounts, driver);
                looseQuads += objectQuads - before;
            }
            catch (Exception e)
            {
                TakeBack();
                Log.ErrorOnce("[Weathering] Baking the weathering of " + thing.def.defName + " failed. It is left out; the rest of the section is not affected: " + e,
                    0x575D0000 + thing.def.shortHash);
            }
        }

        private void EmitOutline(Thing building, Amounts amounts, MapDrawLayer_WeatheringDriver driver)
        {
            Graphic graphic = building.Graphic;
            if (building is Building && !(graphic is Graphic_Linked) && PrintFacts.PrintsItself(building.GetType()) && Described.Said(building.def) == Described.Picture.Auto)
            {
                printsItself = true;
                EmitPrinted((Building)building, amounts, driver);
                return;
            }
            var random = graphic as Graphic_Random;
            if (random != null) graphic = random.SubGraphicFor(building);
            if (graphic == null) return;
            bool linked = graphic is Graphic_Linked;
            Material main = linked ? graphic.MatSingleFor(building) : graphic.MatAt(building.Rotation, building);
            if (main == null) return;
            var source = main.mainTexture as Texture2D;
            if (source == null) return;

            AtlasLayout layout = linked ? AtlasLayout.Link4x4 : AtlasLayout.Single;
            Vector2 drawSize = graphic.drawSize;
            float pixelsPerCell = linked
                ? layout.content * source.width
                : Mathf.Sqrt(source.width * (float)source.height / Mathf.Max(0.01f, drawSize.x * drawSize.y));
            MapCache.Entry entry = MapCache.GetPacked(source, layout, pixelsPerCell);
            if (entry.state != MapCache.State.Ready)
            {
                if (entry.state != MapCache.State.Failed) waiting = true;
                return;
            }

            Material atlas = null;
            Vector2[] atlasUvs = null;
            if (!linked)
            {
                Color32 atlasColor;
                Graphic.TryGetTextureAtlasReplacementInfo(main, building.def.category.ToAtlasGroup(), false, true, out atlas, out atlasUvs, out atlasColor);
            }

            List<LayerSubMesh> captured = driver.Capture.Capture(section, building);
            var moving = linked ? null : building as ThingWithComps;
            if (moving != null && PrintFacts.HasOutsideComp(moving))
            {
                ulong printedSign = driver.Capture.Follow(section, building);
                movable.Add(building);
                movedSign = Fold(movedSign, printedSign, building.thingIDNumber);
            }
            Vector2 scale = main.mainTextureScale;
            Vector2 offset = main.mainTextureOffset;
            float yOffset = OverlayMaterials.YOffset;
            var color = new Color32(OverlayMaterials.Growth(amounts), amounts.grime, amounts.rust, amounts.soot);
            float dusty = OverlayMaterials.DustShift(amounts) + OverlayMaterials.LookShift(building.def);
            LayerSubMesh target = GetSubMesh(entry.material);
            Note(target);
            for (int m = 0; m < captured.Count; m++)
            {
                LayerSubMesh from = captured[m];
                int count = from.verts.Count;
                if (count == 0 || count % 4 != 0 || from.uvs.Count != count) continue;
                if (linked)
                {
                    if (from.material == null || from.material.mainTexture != source) continue;
                    scale = from.material.mainTextureScale;
                    offset = from.material.mainTextureOffset;
                }
                else if (from.material != main && (atlas == null || from.material != atlas)) continue;

                int first = target.verts.Count;
                for (int v = 0; v + 3 < count; v += 4)
                {
                    float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue;
                    if (!linked)
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            Vector3 uv = from.uvs[v + k];
                            if (uv.x < uMin) uMin = uv.x;
                            if (uv.x > uMax) uMax = uv.x;
                            if (uv.y < vMin) vMin = uv.y;
                            if (uv.y > vMax) vMax = uv.y;
                        }
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 position = from.verts[v + k];
                        Vector3 uv = from.uvs[v + k];
                        float u, w;
                        if (linked)
                        {
                            UvBake.Apply(uv.x, uv.y, scale.x, scale.y, offset.x, offset.y, out u, out w);
                        }
                        else
                        {
                            u = uMax - uMin > UvEpsilon ? (uv.x - uMin) / (uMax - uMin) : 0f;
                            w = vMax - vMin > UvEpsilon ? (uv.y - vMin) / (vMax - vMin) : 0f;
                        }
                        moundCorner[k] = position;
                        moundUv[k] = new Vector2(u, w);
                        position.y += yOffset;
                        target.verts.Add(position);
                        target.uvs.Add(new Vector3(entry.uMin + u * entry.uSize, entry.vMin + w * entry.vSize + dusty, 0f));
                        target.colors.Add(color);
                    }
                    quads++;
                    objectQuads++;
                    if (!linked) EmitMounds(building, amounts, entry);
                }
                List<int> tris = from.tris;
                for (int t = 0; t < tris.Count; t++) target.tris.Add(first + tris[t]);
            }

            var withComps = linked ? null : building as ThingWithComps;
            List<LayerSubMesh> parts = withComps != null ? driver.Capture.CompParts(section, withComps) : null;
            if (parts == null) return;
            followed.Clear();
            followed.Add(new Followed { texture = source, uMin = 0f, uMax = 1f, vMin = 0f, vMax = 1f, entry = entry });
            Texture page = atlas != null && atlas != main ? atlas.mainTexture : null;
            if (page != null && page != source && atlasUvs != null && atlasUvs.Length == 4)
            {
                var tile = new Followed { texture = page, uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue, entry = entry };
                for (int k = 0; k < 4; k++)
                {
                    Vector2 uv = atlasUvs[k];
                    if (uv.x < tile.uMin) tile.uMin = uv.x;
                    if (uv.x > tile.uMax) tile.uMax = uv.x;
                    if (uv.y < tile.vMin) tile.vMin = uv.y;
                    if (uv.y > tile.vMax) tile.vMax = uv.y;
                }
                followed.Add(tile);
            }
            EmitParts(parts, color, dusty);
        }
    }
}
