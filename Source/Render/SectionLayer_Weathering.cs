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
        internal static bool LendAll;

        internal static bool AgelessFloors;
        internal int floorQuads;
        internal int seamQuads;
        internal int plainQuads;
        internal int bandQuads;
        internal int slantQuads;
        internal int moundQuads;
        internal int objectQuads;
        internal int sootQuads;
        internal int propQuads;
        internal bool waiting;

        internal static bool BakeNow;

        internal static bool MeasureFollow;
        internal static long FollowTicks;
        internal static int FollowCount;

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
                CellRect at = section.CellRect;
                int failed = step;
                Log.ErrorOnce("[Weathering] Baking a section failed (" + StepNames[failed] + ", section at " + at.minX + "," + at.minZ + Where(e)
                    + "). Its marks are left out until it is baked again: " + e, 0x57580020 + failed);
                ClearSubMeshes(MeshParts.All);
            }
            Meter.End(Meter.Bake);
            Dirty = false;
        }

        private const int StepSetup = 0, StepScan = 1, StepSoot = 2, StepThings = 3, StepWalls = 4, StepFloors = 5, StepChunks = 6, StepFinalize = 7;
        private static readonly string[] StepNames = { "setup", "wall scan", "soot", "things", "walls", "floors", "chunks", "finalize" };
        private int step;

        private static string Where(Exception e)
        {
            string frame = ErrorText.OwnFrame(e.StackTrace);
            if (frame == null && e.InnerException != null) frame = ErrorText.OwnFrame(e.InnerException.StackTrace);
            return frame != null ? ", in " + frame : "";
        }

        private static string In(Exception e)
        {
            string where = Where(e);
            return where.Length > 0 ? " (" + where.Substring(2) + ")" : "";
        }

        private void Bake()
        {
            step = StepSetup;
            ClearSubMeshes(MeshParts.All);
            quads = 0;
            looseQuads = 0;
            partQuads = 0;
            floorQuads = 0;
            seamQuads = 0;
            plainQuads = 0;
            bandQuads = 0;
            slantQuads = 0;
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
            step = StepChunks;
            relevantChangeTypes = printsItself || chunks || movable.Count > 0 ? OverlayMaterials.SectionMask | (ulong)RimWorld.MapMeshFlagDefOf.Things : OverlayMaterials.SectionMask;
            chunkSign = chunks ? ChunkSign(map) : 0UL;
            bakedOnce = true;
            owed = false;
            if (driver.ThingsHidden) ShowThings(false);
            step = StepFinalize;
            long lap = Meter.LapStart();
            FinalizeChanged();
            Meter.Lap(Meter.PartFinalize, lap);
        }

        internal void ShowThings(bool show)
        {
            Material walls = StampPrinter.Material, floors = StampPrinter.FloorMaterial;
            Material bands = WallBands.Material, over = StampPrinter.OverMaterial, soot = WallBands.SootMaterial;
            Material plain = FloorPlain.Material;
            for (int i = 0; i < subMeshes.Count; i++)
            {
                LayerSubMesh sub = subMeshes[i];
                if (sub.material == null || sub.material == bands || sub.material == over || sub.material == soot) continue;
                if (sub.material != walls && sub.material != floors && sub.material != plain && !MapCache.IsSeams(sub.material)) sub.disabled = !show;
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
        private static readonly Dictionary<LentKey, Amounts> sinceAmounts = new Dictionary<LentKey, Amounts>();
        private static readonly List<bool> wallSplit = new List<bool>();
        private static int[] gridSource = new int[0], gridNearest = new int[0], gridDistance = new int[0], gridQueue = new int[0];
        private static readonly List<SootSource> sootSources = new List<SootSource>();
        private static readonly Amounts[] bandBy = new Amounts[8];
        private static readonly byte[] bandSoot = new byte[4];

        private static float[] slantPool = new float[8 * 64];
        private static int[] slantOwners = new int[64];
        private static float[] slantBoxes = new float[4 * 64];
        private static bool[] slantCells = new bool[0];
        private static bool[] slantNear = new bool[0];
        private static readonly SlantEdge[] slantEdges = new SlantEdge[128];
        private static readonly SlantIndex slantIndex = new SlantIndex();
        private static readonly List<int> slantWalls = new List<int>();
        private static int slantCount, slantEdgeCount;
        private static float slantTop;
        internal static bool SlantOff;

        private void BakeStamps(Map map, MapDrawLayer_WeatheringDriver driver)
        {
            step = StepScan;
            Material material = StampPrinter.Material;
            if (material == null) return;
            long lap = Meter.LapStart();
            LayerSubMesh stamps = GetSubMesh(material);
            Material floorMaterial = StampPrinter.FloorMaterial;
            LayerSubMesh floorStamps = null;

            MapDrawLayer_WeatheringDriver.Moment moment = driver.Now();
            float wetness, warmth, dryness, chill;
            WeatheringModel.ClimateOf(moment.facts, out wetness, out warmth, out dryness, out chill);
            StampPrinter.Climate(wetness, warmth, dryness, chill);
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
            bool slanting = !SlantOff && Tuning.Current.wallBands && WallBands.Material != null;
            CellRect slantReach = own.ExpandedBy(2);
            slantWalls.Clear();
            slantCount = 0;
            slantEdgeCount = 0;
            walls.Clear();
            wallAmounts.Clear();
            wallSides.Clear();
            wallDone.Clear();
            sinceAmounts.Clear();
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
                    if (slanting && slantReach.Contains(cell) && PrintFacts.GraphicPrints(building.Graphic)) slantWalls.Add(walls.Count);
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
            if (slantWalls.Count > 0)
            {
                try
                {
                    CollectSlants(driver, around, width, height);
                }
                catch (Exception e)
                {
                    slantCount = 0;
                    slantEdgeCount = 0;
                    Log.ErrorOnce("[Weathering] Reading what the walls of a mod print beyond their cells failed. They keep the marks of their cells: " + e, 0x57580009);
                }
            }
            lap = Meter.Lap(Meter.PartScan, lap);
            step = StepSoot;
            sootSources.Clear();
            SootFacts.Collect(map, own.ExpandedBy(Mathf.CeilToInt(SootRule.MaxDistance)), moment.facts, sootSources);

            lap = Meter.Lap(Meter.PartSoot, lap);
            step = StepThings;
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
                        else amounts = WeatheringModel.Edited(building, place, moment.facts, WeatheringModel.Weathered(amounts, moment.weather, place));
                        driver.Mark(building.thingIDNumber, amounts);
                        if (!amounts.Visible) continue;
                        EmitOutline(building, amounts, driver);
                    }
                    catch (Exception e)
                    {
                        TakeBack();
                        Log.ErrorOnce("[Weathering] Baking the weathering of " + building.def.defName + " failed" + In(e) + ". It is left out; the rest of the section is not affected: " + e,
                            0x575B0000 + building.def.shortHash);
                    }
                }
            }
            lap = Meter.Lap(Meter.PartObjects, lap);
            step = StepWalls;
            bool anyWalls = walls.Count > 0;

            Material bandMaterial = Tuning.Current.wallBands ? WallBands.Material : null;
            Material overMaterial = bandMaterial != null ? StampPrinter.OverMaterial : null;
            bool banded = bandMaterial != null && overMaterial != null && WallBands.SootMaterial != null;
            LayerSubMesh bandMesh = null, overMesh = null, sootMesh = null;
            bool ivyStays = Tuning.Current.keepIvy;

            for (int w = 0; w < walls.Count; w++)
            {
                Building building = walls[w];
                if (!own.Contains(building.Position)) continue;
                int sooted = WallSoot(stamps, building, map, fog, driver, moment, banded ? bandSoot : null);
                int covered = 0;
                if (slantCount > 0 && banded)
                {
                    IntVec3 at = building.Position;
                    if (slantNear[(at.z - around.minZ) * width + (at.x - around.minX)]) covered = SlantRule.CoveredSides(slantPool, slantBoxes, slantIndex, at.x, at.z);
                    for (int side = 0; side < 4; side++)
                        if ((covered & (1 << side)) != 0) bandSoot[side] = 0;
                }
                if (banded && sooted > 0)
                {
                    if (sootMesh == null) sootMesh = GetSubMesh(WallBands.SootMaterial);
                    sooted = WallBands.PrintSoot(sootMesh, building, bandSoot);
                    bandQuads += sooted;
                }
                quads += sooted;
                sootQuads += sooted;
                bool shows = sooted > 0;
                byte most = sooted > 0 ? sootMost : (byte)0;
                byte due = 0;
                Split(w);
                byte ivied = 255;
                bool anySide = false;
                int bandSides = 0;
                for (int p = 0; p < Places.Count; p++)
                {
                    if ((wallSides[w * Places.Count + p] & 15) == 0) continue;
                    anySide = true;
                    Amounts whole;
                    int wholeSides;
                    Resolve(w, (Place)p, driver, moment, forced, out whole, out wholeSides);
                    int parts = forced ? 0 : Parts(building, wholeSides & 15);
                    for (int part = 0; part < (parts > 1 ? parts : 1); part++)
                    {
                        Amounts amounts = whole;
                        int sides = wholeSides;
                        if (parts > 1)
                        {
                            int mask = partSides[part];
                            sides = wholeSides & (mask | (mask << 4));
                            amounts = Amounts.Smaller(whole, WeatheringModel.Weathered(
                                WeatheringModel.AmountsFor(building, (Place)p, moment.facts, moment.epochTick, -1, partPasts[part]), moment.weather, (Place)p));
                        }
                        amounts = WeatheringModel.Edited(building, (Place)p, moment.facts, amounts);
                        if ((sides & 15) == 0 || !amounts.Visible)
                        {
                            ivied = 0;
                            continue;
                        }
                        byte drawn = AutoRule.Drawn(amounts, ivyStays);
                        if (drawn >= Channel.MinVisible) shows = true;
                        if (drawn > most) most = drawn;
                        byte weighed = AutoRule.Weighed(amounts, ivyStays);
                        if (weighed > due) due = weighed;
                        if (banded)
                        {
                            int open = sides & 15 & ~covered;
                            for (int side = 0; side < 4; side++)
                                if ((open & (1 << side)) != 0) bandBy[side] = amounts;
                            bandSides |= open;
                            quads += StampPrinter.Print(stamps, building, amounts, open, StampPrinter.Dust);
                            if (amounts.ivy >= Channel.MinVisible)
                            {
                                if (overMesh == null) overMesh = GetSubMesh(overMaterial);
                                quads += StampPrinter.Print(overMesh, building, amounts, open, StampPrinter.Ivy);
                            }
                        }
                        else quads += StampPrinter.Print(stamps, building, amounts, sides & 15);
                        if (amounts.ivy < ivied) ivied = amounts.ivy;
                        int floorSides = (sides >> 4) & (sides & 15) & ~covered;
                        if (floorSides == 0 || floorMaterial == null) continue;
                        if (!LendAll && !FloorRule.Lends(Weatherable.OwnerOf(building), Tuning.Current.floorOwned, Tuning.Current.floorOthers)) continue;
                        if (floorStamps == null) floorStamps = GetSubMesh(floorMaterial);
                        Func<Map, IntVec3, int> footLaid = AgelessFloors ? null : MapFacts.FloorLaidTick;
                        int printed = 0;
                        float footPart = Tuning.Current.floorAmount;
                        if (footLaid == null) printed = StampPrinter.PrintSkirt(floorStamps, building, FloorRule.Part(amounts, footPart), floorSides);
                        else
                        {
                            for (int side = 0; side < 4; side++)
                            {
                                if ((floorSides & (1 << side)) == 0) continue;
                                IntVec3 footCell = building.Position + GenAdj.CardinalDirections[side];
                                int laid = footLaid(map, footCell);
                                Amounts foot = FloorRule.Part(Since(w, (Place)p, amounts, laid, WeatheringModel.PastAt(map, footCell), moment), footPart);
                                if (foot.Visible) printed += StampPrinter.PrintSkirt(floorStamps, building, foot, 1 << side);
                            }
                        }
                        quads += printed;
                        floorQuads += printed;
                    }
                }
                if (banded)
                {
                    int corners = Weatherable.OpenCorners(building, Weatherable.ExposedSides(building)) & ~(covered >> 4);
                    for (int c = 0; c < 4; c++)
                    {
                        if ((corners & (1 << c)) == 0) continue;
                        IntVec3 across = building.Position + GenAdj.CardinalDirections[c] + GenAdj.CardinalDirections[(c + 1) & 3];
                        Amounts amounts;
                        int unused;
                        Place acrossAt = Weatherable.PlaceOf(map, across);
                        Resolve(w, acrossAt, driver, moment, forced, out amounts, out unused);
                        bandBy[4 + c] = WeatheringModel.Edited(building, acrossAt, moment.facts, amounts);
                    }
                    if (bandSides != 0 || corners != 0)
                    {
                        if (bandMesh == null) bandMesh = GetSubMesh(bandMaterial);
                        int printed = WallBands.Print(bandMesh, building, bandSides, corners, bandBy);
                        quads += printed;
                        bandQuads += printed;
                        if (printed > 0)
                        {
                            shows = true;
                            for (int c = 0; c < 4; c++)
                            {
                                if ((corners & (1 << c)) == 0) continue;
                                byte drawn = AutoRule.Drawn(bandBy[4 + c], ivyStays);
                                if (drawn > most) most = drawn;
                                byte weighed = AutoRule.Weighed(bandBy[4 + c], ivyStays);
                                if (weighed > due) due = weighed;
                            }
                        }
                    }
                }
                if (Tuning.Current.ivy)
                {
                    if (!anySide) ivied = NeighbourIvy(building, around, width, driver, moment, forced);
                    if (ivied > 0)
                    {
                        if (banded && overMesh == null) overMesh = GetSubMesh(overMaterial);
                        quads += StampPrinter.PrintCover(banded ? overMesh : stamps, building, ivied);
                    }
                }
                driver.Mark(building.thingIDNumber, shows ? (most >= Channel.MinVisible ? most : Channel.MinVisible) : (byte)0, shows ? due : (byte)0);
            }

            for (int e = 0; e < slantEdgeCount && banded; e++)
            {
                SlantEdge edge = slantEdges[e];
                float midX = (edge.ax + edge.bx) * 0.5f, midZ = (edge.az + edge.bz) * 0.5f;
                var inner = new IntVec3(Mathf.FloorToInt(midX - edge.nx * 0.05f), 0, Mathf.FloorToInt(midZ - edge.nz * 0.05f));
                if (!own.Contains(inner)) continue;
                var before = new IntVec3(Mathf.FloorToInt(midX + edge.nx * 0.3f), 0, Mathf.FloorToInt(midZ + edge.nz * 0.3f));
                if (before.InBounds(map) && fog.IsFogged(before)) continue;
                Amounts amounts;
                int unused;
                Place beforeAt = Weatherable.PlaceOf(map, before);
                Resolve(edge.owner, beforeAt, driver, moment, forced, out amounts, out unused);
                amounts = WeatheringModel.Edited(walls[edge.owner], beforeAt, moment.facts, amounts);
                if (bandMesh == null) bandMesh = GetSubMesh(bandMaterial);
                int printed = WallBands.PrintSlant(bandMesh, edge, slantTop + OverlayMaterials.YOffset, amounts);
                quads += printed;
                bandQuads += printed;
                slantQuads += printed;
                Building owner = walls[edge.owner];
                if (printed > 0 && own.Contains(owner.Position)) driver.MarkMore(owner.thingIDNumber, AutoRule.Drawn(amounts, ivyStays), AutoRule.Weighed(amounts, ivyStays));
            }

            lap = Meter.Lap(Meter.PartWalls, lap);
            step = StepFloors;
            bool stamping = floorMaterial != null;
            bool lendOwned = LendAll || Tuning.Current.floorOwned, lendOthers = LendAll || Tuning.Current.floorOthers;
            bool lendEvery = lendOwned && lendOthers;
            if (anyWalls && stamping && (lendOwned || lendOthers)) FloorRule.Nearest(gridSource, width, height, gridNearest, gridDistance, gridQueue);
            else anyWalls = false;
            RoofGrid roofs = map.roofGrid;
            TerrainGrid terrains = map.terrainGrid;
            CellIndices indices = map.cellIndices;
            bool anyMarked = driver.MarkedCells.Count > 0;
            bool seams = Tuning.Current.floorSeams;
            float floorPart = Tuning.Current.floorAmount;
            Func<TerrainDef, bool> leftOut = FloorFacts.LeftOut;
            Func<Map, IntVec3, int> floorLaid = AgelessFloors ? null : MapFacts.FloorLaidTick;
            Func<Map, IntVec3, int> bridgeLaid = AgelessFloors ? null : MapFacts.BridgeLaidTick;
            byte[] shownGrid = driver.FloorShownGrid();
            foreach (IntVec3 cell in own)
            {
                int index = (cell.z - around.minZ) * width + (cell.x - around.minX);
                int cellIndex = indices.CellToIndex(cell);
                shownGrid[cellIndex] = 0;
                int w = anyWalls ? gridNearest[index] : -1;
                int distance = anyWalls ? gridDistance[index] : -1;
                bool nearWall = w >= 0 && distance >= 1;
                if (nearWall && !lendEvery) nearWall = FloorRule.Lends(Weatherable.OwnerOf(walls[w]), lendOwned, lendOthers);
                TerrainDef terrain = terrains.TerrainAt(cell);
                bool outTop = leftOut != null && terrain != null && leftOut(terrain);
                bool bridge = terrain != null && terrain.bridge && !outTop;
                TerrainDef foundation = terrains.FoundationAt(cell);
                bool founded = foundation != null && foundation.bridge && (leftOut == null || !leftOut(foundation));
                if (!bridge && !founded)
                {
                    if (anyMarked) driver.MarkCell(cellIndex, false);
                    if (!nearWall && (fog.IsFogged(cell) || !WeatheringModel.EditedAt(map, cell))) continue;
                }
                Place at = Place.Sky;
                Amounts bare = default(Amounts), self = default(Amounts);
                bool shows = false;
                if ((bridge || founded) && !fog.IsFogged(cell))
                {
                    at = Weatherable.PlaceOf(map, cell);
                    bare = FloorRule.Amount(WeatheringModel.Weathered(WeatheringModel.AmountsForBridge(map, cell, at, moment.facts, moment.epochTick), moment.weather, at), 1);
                    self = WeatheringModel.EditedCell(map, cell, at, moment.facts, bare);
                    if (founded && self.Visible)
                    {
                        try
                        {
                            shows = EmitProps(map, terrains, cell, foundation, self);
                        }
                        catch (Exception e)
                        {
                            Log.ErrorOnce("[Weathering] Baking the weathering of the picture under a bridge (" + foundation.defName + ") failed. It is left out: " + e,
                                0x57600000 + foundation.shortHash);
                        }
                    }
                }
                if (!stamping || outTop || !Weatherable.IsOpenFloor(map, cell))
                {
                    if (founded)
                    {
                        driver.MarkCell(cellIndex, shows);
                        if (shows) shownGrid[cellIndex] = Most(self, false);
                    }
                    continue;
                }
                if (bridge)
                {
                    Amounts show = bare;
                    if (nearWall)
                    {
                        Amounts from;
                        int fromSides;
                        Resolve(w, at, driver, moment, forced, out from, out fromSides);
                        int bridgeTick = bridgeLaid != null ? bridgeLaid(map, cell) : -1;
                        if (from.Visible) from = Since(w, at, from, bridgeTick, WeatheringModel.PastAt(map, cell), moment);
                        Amounts near = from.Visible ? FloorRule.Part(FloorRule.Amount(from, distance), floorPart) : default(Amounts);
                        if (near.moss > show.moss) show.moss = near.moss;
                        if (near.grime > show.grime) show.grime = near.grime;
                        if (near.dust > show.dust) show.dust = near.dust;
                        if (near.ivy > show.ivy) show.ivy = near.ivy;
                    }
                    show = WeatheringModel.EditedCell(map, cell, at, moment.facts, show);
                    Amounts off = bridgeLaid != null ? show : self;
                    if (founded) driver.MarkCell(cellIndex, shows || off.Visible);
                    if (!show.Visible)
                    {
                        if (founded && shows) shownGrid[cellIndex] = Most(self, false);
                        continue;
                    }
                    bool inSeams = seams && (show.moss >= Channel.MinVisible || show.ivy >= Channel.MinVisible) && Seamed(cell, terrain, show);
                    if (founded) shownGrid[cellIndex] = Most(off, inSeams);
                    if (floorStamps == null) floorStamps = GetSubMesh(floorMaterial);
                    int laid = StampPrinter.PrintFloor(floorStamps, cell, show, Weatherable.OpenFloorSides(map, cell), !inSeams);
                    quads += laid;
                    floorQuads += laid;
                    continue;
                }
                if (founded)
                {
                    driver.MarkCell(cellIndex, shows);
                    if (shows) shownGrid[cellIndex] = Most(self, false);
                }
                Place floorAt = Weatherable.PlaceOf(map, cell);
                Amounts take = default(Amounts);
                if (nearWall)
                {
                    Amounts wall;
                    int sides;
                    Resolve(w, floorAt, driver, moment, forced, out wall, out sides);
                    if (wall.Visible)
                    {
                        int floorTick = floorLaid != null ? floorLaid(map, cell) : -1;
                        wall = Since(w, floorAt, wall, floorTick, WeatheringModel.PastAt(map, cell), moment);
                        take = FloorRule.Part(FloorRule.Amount(wall, distance), floorPart);
                    }
                }
                take = WeatheringModel.EditedCell(map, cell, floorAt, moment.facts, take);
                if (!take.Visible) continue;
                bool seamed = seams && (take.moss >= Channel.MinVisible || take.ivy >= Channel.MinVisible) && Seamed(cell, terrain, take);
                if (floorStamps == null) floorStamps = GetSubMesh(floorMaterial);
                int printed = StampPrinter.PrintFloor(floorStamps, cell, take, Weatherable.OpenFloorSides(map, cell), !seamed);
                quads += printed;
                floorQuads += printed;
                byte most = Most(take, seamed);
                if (most > shownGrid[cellIndex]) shownGrid[cellIndex] = most;
                if (most >= Channel.MinVisible) driver.MarkCell(cellIndex, true);
            }
            Meter.Lap(Meter.PartFloors, lap);
        }

        private static byte sootMost;

        private static int WallSoot(LayerSubMesh stamps, Building wall, Map map, FogGrid fog, MapDrawLayer_WeatheringDriver driver, MapDrawLayer_WeatheringDriver.Moment moment, byte[] into)
        {
            if (into != null) into[0] = into[1] = into[2] = into[3] = 0;
            sootMost = 0;
            bool burned = driver.Memory.NoteBurning(wall.thingIDNumber, moment.epoch, moment.stamp, BuildingState.Burning(wall));
            if (!burned && sootSources.Count == 0 && !WeatheringModel.Forced.HasValue && !WeatheringModel.Edited(wall)) return 0;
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
                if (soot < Channel.MinVisible) continue;
                if (soot > sootMost) sootMost = soot;
                if (into != null)
                {
                    into[side] = soot;
                    printed++;
                }
                else printed += StampPrinter.PrintSoot(stamps, wall, side, soot);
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
                    amounts = WeatheringModel.Edited(walls[n], (Place)p, moment.facts, amounts);
                    byte here = (sides & 15) != 0 && amounts.Visible ? amounts.ivy : (byte)0;
                    if (here < least) least = here;
                }
                if (any && least > most) most = least;
            }
            return most;
        }

        private void CollectSlants(MapDrawLayer_WeatheringDriver driver, CellRect around, int width, int height)
        {
            slantTop = 0f;
            int cells = width * height;
            if (slantNear.Length < cells)
            {
                slantNear = new bool[cells];
                slantCells = new bool[cells];
            }
            bool cleared = false;
            for (int i = 0; i < slantWalls.Count; i++)
            {
                int w = slantWalls[i];
                Building wall = walls[w];
                var linked = wall.Graphic as Graphic_Linked;
                Material single = linked != null ? linked.MatSingleFor(wall) : null;
                Texture atlas = single != null ? single.mainTexture : null;
                if (atlas == null) continue;
                IntVec3 cell = wall.Position;
                List<LayerSubMesh> captured = driver.Capture.Capture(section, wall);
                for (int m = 0; m < captured.Count; m++)
                {
                    LayerSubMesh from = captured[m];
                    int count = from.verts.Count;
                    if (count == 0 || count % 4 != 0 || from.material == null || from.material.mainTexture != atlas) continue;
                    for (int v = 0; v + 3 < count; v += 4)
                    {
                        bool beyond = false;
                        for (int k = 0; k < 4 && !beyond; k++)
                        {
                            Vector3 at = from.verts[v + k];
                            beyond = at.x < cell.x - 0.02f || at.x > cell.x + 1.02f || at.z < cell.z - 0.02f || at.z > cell.z + 1.02f;
                        }
                        if (!beyond) continue;
                        if (slantCount == slantOwners.Length)
                        {
                            Array.Resize(ref slantPool, slantPool.Length * 2);
                            Array.Resize(ref slantOwners, slantOwners.Length * 2);
                            Array.Resize(ref slantBoxes, slantBoxes.Length * 2);
                        }
                        if (!cleared)
                        {
                            Array.Clear(slantNear, 0, cells);
                            cleared = true;
                        }
                        float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                        for (int k = 0; k < 4; k++)
                        {
                            Vector3 at = from.verts[v + k];
                            slantPool[slantCount * 8 + 2 * k] = at.x;
                            slantPool[slantCount * 8 + 2 * k + 1] = at.z;
                            if (at.y > slantTop) slantTop = at.y;
                            if (at.x < x0) x0 = at.x;
                            if (at.x > x1) x1 = at.x;
                            if (at.z < z0) z0 = at.z;
                            if (at.z > z1) z1 = at.z;
                        }
                        slantOwners[slantCount++] = w;
                        int nearX0 = Mathf.Max(around.minX, Mathf.FloorToInt(x0 - 0.3f)), nearX1 = Mathf.Min(around.maxX, Mathf.FloorToInt(x1 + 0.3f));
                        int nearZ0 = Mathf.Max(around.minZ, Mathf.FloorToInt(z0 - 0.3f)), nearZ1 = Mathf.Min(around.maxZ, Mathf.FloorToInt(z1 + 0.3f));
                        for (int z = nearZ0; z <= nearZ1; z++)
                            for (int x = nearX0; x <= nearX1; x++) slantNear[(z - around.minZ) * width + (x - around.minX)] = true;
                    }
                }
            }
            if (slantCount == 0) return;
            for (int i = 0; i < cells; i++) slantCells[i] = gridSource[i] >= 0;
            SlantRule.Boxes(slantPool, slantCount, slantBoxes);
            slantIndex.Build(slantBoxes, slantCount, around.minX, around.minZ, width, height);
            slantEdgeCount = SlantRule.Edges(slantPool, slantOwners, slantBoxes, slantCount, slantIndex,
                new SlantRule.Cells { minX = around.minX, minZ = around.minZ, width = width, height = height, wall = slantCells }, slantEdges);
        }

        private static void Split(int w)
        {
            if (wallSplit[w]) return;
            int sky, porch, soil, indoor;
            Weatherable.SidesByPlace(walls[w], Weatherable.ExposedSides(walls[w]), out sky, out porch, out soil, out indoor);
            wallSides[w * Places.Count + (int)Place.Sky] = sky;
            wallSides[w * Places.Count + (int)Place.Porch] = porch;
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
            amounts = WeatheringModel.AmountsFor(building, place, moment.facts, moment.epochTick, -1, wallSides[slot] & 15);
            sides = wallSides[slot];
            sides |= Weatherable.FloorSides(building, sides) << 4;
            if (!forced) amounts = driver.Memory.Settle(Places.Key(building.thingIDNumber, place), moment.epoch, moment.stamp, amounts, sides, BuildingState.Health(building), out sides);
            amounts = WeatheringModel.Weathered(amounts, moment.weather, place);
            wallAmounts[slot] = amounts;
            wallSides[slot] = sides;
            wallDone[slot] = true;
        }

        private static Amounts Since(int w, Place place, Amounts shown, int laid, PlacePast past, MapDrawLayer_WeatheringDriver.Moment moment)
        {
            if (laid < 0 && past.count == 0)
            {
                if (shown.ivy == 0 || past.holed || Places.Outdoors(place) || WeatheringModel.Forced.HasValue) return shown;
                var shut = new LentKey { slotDay = ((long)(w * Places.Count + (int)place) << 32) | uint.MaxValue, past = past };
                Amounts lent;
                if (sinceAmounts.TryGetValue(shut, out lent)) return lent;
                byte left = WeatheringModel.AmountsFor(walls[w], place, moment.facts, moment.epochTick, -1, past).ivy;
                if (left < shown.ivy) shown.ivy = left;
                sinceAmounts[shut] = shown;
                return shown;
            }
            int day = laid >= 0 ? (int)(((long)laid + Schedule.TicksPerDay - 1) / Schedule.TicksPerDay) : -1;
            var key = new LentKey { slotDay = ((long)(w * Places.Count + (int)place) << 32) | (uint)day, past = past };
            Amounts capped;
            if (sinceAmounts.TryGetValue(key, out capped)) return capped;
            Amounts own = WeatheringModel.AmountsFor(walls[w], place, moment.facts, moment.epochTick, day >= 0 ? day * Schedule.TicksPerDay : -1, past);
            own = WeatheringModel.Weathered(own, moment.weather, place);
            capped = Amounts.Smaller(shown, own);
            sinceAmounts[key] = capped;
            return capped;
        }

        private struct LentKey : IEquatable<LentKey>
        {
            public long slotDay;
            public PlacePast past;

            public bool Equals(LentKey other)
            {
                return slotDay == other.slotDay && past.Same(other.past);
            }

            public override bool Equals(object other)
            {
                return other is LentKey && Equals((LentKey)other);
            }

            public override int GetHashCode()
            {
                return slotDay.GetHashCode() * 31 + past.Hash();
            }
        }

        private static readonly int[] partSides = new int[4];
        private static readonly PlacePast[] partPasts = new PlacePast[4];

        private static int Parts(Building building, int sides)
        {
            Map map = building.Map;
            int parts = 0;
            for (int i = 0; i < 4; i++)
            {
                int bit = 1 << i;
                if ((sides & bit) == 0) continue;
                PlacePast past = WeatheringModel.PastAt(map, building.Position + GenAdj.CardinalDirections[i]);
                int k = 0;
                while (k < parts && !partPasts[k].Same(past)) k++;
                if (k == parts)
                {
                    partPasts[parts] = past;
                    partSides[parts] = 0;
                    parts++;
                }
                partSides[k] |= bit;
            }
            return parts;
        }

        private static byte Most(Amounts amounts, bool seamed)
        {
            int most = amounts.moss;
            if (amounts.grime > most) most = amounts.grime;
            if (amounts.dust > most) most = amounts.dust;
            int ivy = seamed ? FloorRule.SeamIvy(amounts.ivy) : amounts.ivy;
            if (ivy > most) most = ivy;
            return (byte)most;
        }

        private bool Seamed(IntVec3 cell, TerrainDef terrain, Amounts take)
        {
            bool seamed = false, drew = false;
            try
            {
                seamed = EmitSeams(cell, terrain, take, out drew);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Baking the moss in the seams of a floor (" + terrain.defName + ") failed. It keeps the marks it had: " + e,
                    0x57620000 + terrain.shortHash);
            }
            if (drew)
            {
                quads++;
                floorQuads++;
                seamQuads++;
            }
            return seamed;
        }

        private bool EmitSeams(IntVec3 cell, TerrainDef terrain, Amounts take, out bool drew)
        {
            drew = false;
            Material material = null;
            Texture2D picture = FloorFacts.Picture(terrain);
            if (picture != null)
            {
                MapCache.Entry entry = MapCache.GetSeams(picture);
                if (entry.state == MapCache.State.Ready)
                {
                    if (!entry.plain) material = entry.material;
                }
                else if (entry.state != MapCache.State.Failed)
                {
                    waiting = true;
                    return false;
                }
            }
            bool own = material != null;
            if (!own) material = FloorPlain.Material;
            if (material == null) return false;
            int ivyStep = FloorRule.SeamIvyStep(take.ivy);
            if (take.moss < Channel.MinVisible && ivyStep == 0) return true;
            if (!own) plainQuads++;
            LayerSubMesh target = GetSubMesh(material);
            float y = AltitudeLayer.Floor.AltitudeFor();
            var color = new Color32(take.moss, 0, 0, 0);
            float push = 2f * ivyStep;
            const float part = 1f / FloorSeamGenerator.CellsPerPicture;
            float u0 = (cell.x % FloorSeamGenerator.CellsPerPicture) * part, u1 = u0 + part;
            float v0 = (cell.z % FloorSeamGenerator.CellsPerPicture) * part, v1 = v0 + part;
            int first = target.verts.Count;
            target.verts.Add(new Vector3(cell.x, y, cell.z));
            target.verts.Add(new Vector3(cell.x, y, cell.z + 1));
            target.verts.Add(new Vector3(cell.x + 1, y, cell.z + 1));
            target.verts.Add(new Vector3(cell.x + 1, y, cell.z));
            target.uvs.Add(new Vector3(u0, v0 + push, 0f));
            target.uvs.Add(new Vector3(u0, v1 + push, 0f));
            target.uvs.Add(new Vector3(u1, v1 + push, 0f));
            target.uvs.Add(new Vector3(u1, v0 + push, 0f));
            for (int k = 0; k < 4; k++) target.colors.Add(color);
            target.tris.Add(first);
            target.tris.Add(first + 1);
            target.tris.Add(first + 2);
            target.tris.Add(first);
            target.tris.Add(first + 2);
            target.tris.Add(first + 3);
            drew = true;
            return true;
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

        private static bool Shows(List<LayerSubMesh> captured, Material main, Material atlas, Texture2D source)
        {
            for (int m = 0; m < captured.Count; m++)
            {
                LayerSubMesh from = captured[m];
                int count = from.verts.Count;
                if (count < 4 || from.uvs.Count != count) continue;
                if (from.material == main) return true;
                if (atlas == null || from.material != atlas) continue;
                for (int v = 0; v + 3 < count; v += 4)
                {
                    float uMin, uMax, vMin, vMax;
                    UvRange(from, v, out uMin, out uMax, out vMin, out vMax);
                    if (PrintFacts.PictureOn(atlas.mainTexture, uMin, uMax, vMin, vMax) == source) return true;
                }
            }
            return false;
        }

        private static readonly Vector2[] printedTile = new Vector2[4];

        private static bool PrintedPicture(List<LayerSubMesh> captured, out Material main, out Material atlas, out Texture2D source)
        {
            main = null;
            atlas = null;
            source = null;
            for (int m = 0; m < captured.Count; m++)
            {
                LayerSubMesh from = captured[m];
                int count = from.verts.Count;
                if (count < 4 || from.uvs.Count != count || from.material == null) continue;
                var texture = from.material.mainTexture as Texture2D;
                if (texture == null) continue;
                bool page = PrintFacts.IsPage(texture);
                for (int v = 0; v + 3 < count; v += 4)
                {
                    float uMin, uMax, vMin, vMax;
                    UvRange(from, v, out uMin, out uMax, out vMin, out vMax);
                    Texture2D picture = PictureOf(texture, page, uMin, uMax, vMin, vMax);
                    if (picture == null) continue;
                    main = from.material;
                    source = picture;
                    if (page)
                    {
                        atlas = from.material;
                        printedTile[0] = new Vector2(uMin, vMin);
                        printedTile[1] = new Vector2(uMin, vMax);
                        printedTile[2] = new Vector2(uMax, vMax);
                        printedTile[3] = new Vector2(uMax, vMin);
                    }
                    return true;
                }
            }
            return false;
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
                    MapCache.Entry entry = MapCache.GetPacked(picture, AtlasLayout.Single, pixelsPerCell, OverlayMaterials.IsRimOnly(building.def));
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
                amounts = WeatheringModel.EditedCell(map, cell, place, moment.facts, amounts, thing.def);
                amounts.soot = 0;
                if (!amounts.Visible) return;
                int before = objectQuads;
                EmitOutline(thing, amounts, driver);
                looseQuads += objectQuads - before;
            }
            catch (Exception e)
            {
                TakeBack();
                Log.ErrorOnce("[Weathering] Baking the weathering of " + thing.def.defName + " failed" + In(e) + ". It is left out; the rest of the section is not affected: " + e,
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

            Material atlas = null;
            Vector2[] atlasUvs = null;
            if (!linked)
            {
                Color32 atlasColor;
                Graphic.TryGetTextureAtlasReplacementInfo(main, building.def.category.ToAtlasGroup(), false, true, out atlas, out atlasUvs, out atlasColor);
            }

            List<LayerSubMesh> captured = driver.Capture.Capture(section, building);
            if (!linked && PrintFacts.GraphicPrints(graphic) && !Shows(captured, main, atlas, source))
            {
                if (!PrintedPicture(captured, out main, out atlas, out source)) return;
                atlasUvs = atlas != null ? printedTile : null;
            }

            AtlasLayout layout = linked ? AtlasLayout.Link4x4 : AtlasLayout.Single;
            Vector2 drawSize = graphic.drawSize;
            float pixelsPerCell = linked
                ? layout.content * source.width
                : Mathf.Sqrt(source.width * (float)source.height / Mathf.Max(0.01f, drawSize.x * drawSize.y));
            MapCache.Entry entry = MapCache.GetPacked(source, layout, pixelsPerCell, OverlayMaterials.IsRimOnly(building.def));
            if (entry.state != MapCache.State.Ready)
            {
                if (entry.state != MapCache.State.Failed) waiting = true;
                return;
            }

            var moving = linked ? null : building as ThingWithComps;
            if (moving != null && PrintFacts.HasOutsideComp(moving))
            {
                long followBegan = MeasureFollow ? Meter.Now() : 0L;
                ulong printedSign = driver.Capture.Follow(section, building);
                if (MeasureFollow)
                {
                    FollowTicks += Meter.Now() - followBegan;
                    FollowCount++;
                }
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
            Texture page = atlas != null ? atlas.mainTexture : null;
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
