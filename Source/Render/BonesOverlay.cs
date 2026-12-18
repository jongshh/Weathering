using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Model;
using Weathering.Sources;

namespace Weathering.Render
{
    internal sealed class BonesOverlay
    {
        private sealed class Entry
        {
            public Corpse corpse;
            public int id;
            public IntVec3 cell;
            public int spawned;
            public int clothes;
            public long stamp;
            public int readFrame = -100000;
            public int seenFrame;
            public int count;
            public readonly Material[] over = new Material[2];
            public readonly Mesh[] source = new Mesh[2];
            public readonly ulong[] shape = new ulong[2];
            public readonly Matrix4x4[] matrix = new Matrix4x4[2];
            public Amounts amounts;
            public bool waiting;
            public int waitedFrom;
        }

        private const int ListEvery = 30, ReadEvery = 1800, MostInView = 120, ReadsAFrame = 4;
        private const int WaitFrames = 30, MostPutOff = 8;
        private const double ReadMs = 0.3, BusyFrameMs = 0.6;
        private int putOff;
        private readonly Dictionary<int, Entry> known = new Dictionary<int, Entry>();
        private readonly List<Entry> shown = new List<Entry>();
        private readonly BonesFacts.Plane[] planes = new BonesFacts.Plane[2];
        private CellRect listedView;
        private int listedFrame = -100000;
        private bool wasOn;

        internal int corpses, quads;
        internal bool Active { get { return wasOn; } }

        internal void WeighAgain()
        {
            foreach (Entry entry in known.Values) entry.stamp = long.MinValue;
        }

        internal bool TryShown(int id, out Amounts amounts, out int planes, out int clothes)
        {
            Entry entry;
            amounts = default(Amounts);
            planes = 0;
            clothes = -1;
            if (!known.TryGetValue(id, out entry)) return false;
            amounts = entry.amounts;
            clothes = entry.clothes;
            for (int p = 0; p < entry.count; p++)
                if (entry.over[p] != null) planes++;
            return true;
        }

        internal void Draw(MapDrawLayer_WeatheringDriver driver, Map map)
        {
            Tuning tuning = Tuning.Current;
            bool on = tuning.enabled && tuning.looseBones && map != null && !driver.ThingsHidden;
            corpses = 0;
            quads = 0;
            if (!on)
            {
                if (wasOn)
                {
                    wasOn = false;
                    known.Clear();
                    shown.Clear();
                    listedFrame = -100000;
                }
                return;
            }
            wasOn = true;
            int frame = Time.frameCount;
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(2);
            if (frame - listedFrame >= ListEvery || view != listedView) List(map, view, frame);
            if (shown.Count == 0) return;

            MapDrawLayer_WeatheringDriver.Moment moment = driver.Now();
            int reads = 0;
            int ready = MapCache.ReadyVersion;
            bool busy = Meter.FrameMs >= BusyFrameMs && putOff < MostPutOff;
            bool owed = false;
            long began = 0L;
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                Entry entry = shown[i];
                Corpse corpse = entry.corpse;
                if (!corpse.Spawned || corpse.Map != map)
                {
                    known.Remove(entry.id);
                    shown.RemoveAt(i);
                    continue;
                }
                try
                {
                    bool due = entry.stamp != moment.stamp || corpse.Position != entry.cell || corpse.spawnedTick != entry.spawned
                        || (entry.waiting && (entry.waitedFrom != ready || frame - entry.readFrame >= WaitFrames))
                        || frame - entry.readFrame >= ReadEvery + (entry.id & 63) || BonesFacts.Clothes(corpse) != entry.clothes;
                    if (due)
                    {
                        if (busy || reads >= ReadsAFrame || (reads > 0 && Meter.Ms(Meter.Now() - began) >= ReadMs))
                        {
                            owed = true;
                        }
                        else
                        {
                            if (reads == 0) began = Meter.Now();
                            reads++;
                            Read(entry, map, moment, frame);
                            entry.waitedFrom = ready;
                        }
                    }
                    if (entry.count == 0 || !entry.amounts.Visible) continue;
                    corpses++;
                    var color = OverlayMaterials.ColorOf(entry.amounts);
                    float dusty = OverlayMaterials.DustShift(entry.amounts);
                    for (int p = 0; p < entry.count; p++)
                    {
                        Material over = entry.over[p];
                        if (over == null) continue;
                        PlaneShapes.Plane plane = PlaneShapes.Of(entry.source[p]);
                        if (plane == null) continue;
                        int number = 1 + (int)(Hash.Mix(entry.id, 8301 + p) % 100U);
                        Mesh mesh = RealtimeParts.PlaneMesh(plane, RealtimeParts.Key(entry.shape[p], color, color, number, dusty, 0), frame, number, dusty, color);
                        if (mesh == null) continue;
                        Graphics.DrawMesh(mesh, entry.matrix[p], over, 0);
                        quads++;
                    }
                }
                catch (Exception e)
                {
                    entry.count = 0;
                    entry.readFrame = frame;
                    Log.ErrorOnce("[Weathering] Drawing the weathering of " + corpse.def.defName + " failed. It gets none: " + e, 0x575E0000 + corpse.def.shortHash);
                }
            }
            putOff = busy && owed ? putOff + 1 : 0;
        }

        private void List(Map map, CellRect view, int frame)
        {
            listedFrame = frame;
            listedView = view;
            shown.Clear();
            List<Thing> all = map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse);
            FogGrid fog = map.fogGrid;
            for (int i = 0; i < all.Count && shown.Count < MostInView; i++)
            {
                var corpse = all[i] as Corpse;
                if (corpse == null || !view.Contains(corpse.Position) || !BonesFacts.IsBones(corpse) || fog.IsFogged(corpse.Position)) continue;
                Entry entry;
                if (!known.TryGetValue(corpse.thingIDNumber, out entry))
                {
                    entry = new Entry { corpse = corpse, id = corpse.thingIDNumber, clothes = -1 };
                    known[entry.id] = entry;
                }
                entry.seenFrame = frame;
                shown.Add(entry);
            }
            if (known.Count > shown.Count + 256)
            {
                var gone = new List<int>();
                foreach (KeyValuePair<int, Entry> pair in known)
                    if (pair.Value.seenFrame != frame && !pair.Value.corpse.Spawned) gone.Add(pair.Key);
                for (int i = 0; i < gone.Count; i++) known.Remove(gone[i]);
            }
        }

        private void Read(Entry entry, Map map, MapDrawLayer_WeatheringDriver.Moment moment, int frame)
        {
            Corpse corpse = entry.corpse;
            entry.readFrame = frame;
            entry.stamp = moment.stamp;
            entry.cell = corpse.Position;
            entry.spawned = corpse.spawnedTick;
            entry.count = 0;
            entry.waiting = false;

            int clothes = BonesFacts.Clothes(corpse);
            if (entry.clothes >= 0 && clothes < entry.clothes)
            {
                Action<Thing> note = LooseFacts.NoteStripped;
                if (note != null) note(corpse);
            }
            entry.clothes = clothes;

            int placed = LooseFacts.PlacedOfCorpse(corpse, moment.facts);
            Place place = Weatherable.PlaceOf(map, entry.cell);
            Amounts amounts = WeatheringModel.AmountsForLoose(corpse.def, MaterialKind.Stone, map, entry.cell, place, moment.facts, moment.epochTick, placed);
            amounts = WeatheringModel.Weathered(amounts, moment.weather, place);
            amounts = WeatheringModel.EditedCell(map, entry.cell, place, moment.facts, amounts, corpse.def);
            amounts.soot = 0;
            amounts.rust = 0;
            entry.amounts = amounts;
            if (!amounts.Visible) return;

            float top;
            int count = BonesFacts.Planes(corpse, planes, out top);
            if (count == 0)
            {
                entry.waiting = true;
                return;
            }
            for (int p = 0; p < count; p++)
            {
                BonesFacts.Plane found = planes[p];
                PlaneShapes.Plane plane = PlaneShapes.Of(found.mesh);
                entry.over[p] = null;
                entry.source[p] = found.mesh;
                if (plane == null) continue;
                var source = found.main.mainTexture as Texture2D;
                if (source == null) continue;
                float xMin = float.MaxValue, xMax = float.MinValue, zMin = float.MaxValue, zMax = float.MinValue;
                for (int k = 0; k < plane.verts.Length; k++)
                {
                    Vector3 v = plane.verts[k];
                    if (v.x < xMin) xMin = v.x;
                    if (v.x > xMax) xMax = v.x;
                    if (v.z < zMin) zMin = v.z;
                    if (v.z > zMax) zMax = v.z;
                }
                Matrix4x4 matrix = found.matrix;
                float wide = (xMax - xMin) * new Vector3(matrix.m00, matrix.m10, matrix.m20).magnitude;
                float deep = (zMax - zMin) * new Vector3(matrix.m02, matrix.m12, matrix.m22).magnitude;
                float pixelsPerCell = Mathf.Sqrt(source.width * (float)source.height / Mathf.Max(0.01f, wide * deep));
                MapCache.Entry map2 = MapCache.GetOutline(source, AtlasLayout.Single, pixelsPerCell, false);
                if (map2.state != MapCache.State.Ready)
                {
                    if (map2.state != MapCache.State.Failed) entry.waiting = true;
                    continue;
                }
                matrix.m13 = top + OverlayMaterials.YOffset * (1 + p);
                entry.matrix[p] = matrix;
                entry.over[p] = map2.over;
                entry.shape[p] = PlaneShapes.Step(9UL, (uint)found.mesh.GetInstanceID());
            }
            entry.count = count;
        }
    }
}
