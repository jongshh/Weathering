using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Sources;

namespace Weathering.Render
{
    internal sealed class RealtimeStill
    {
        private const int HoldFrames = 20;

        private readonly List<LayerSubMesh> drawn = new List<LayerSubMesh>();
        private readonly List<LayerSubMesh> used = new List<LayerSubMesh>();
        private ulong signature;
        private bool built;
        private int builtAt;

        internal int rebuilds;

        internal void Forget()
        {
            built = false;
        }

        internal static ulong Signature(List<RealtimeItem> items)
        {
            ulong hash = 1469598103934665603UL;
            for (int i = 0; i < items.Count; i++)
            {
                RealtimeItem item = items[i];
                if (item.group != 0) continue;
                Building thing = item.thing;
                IntVec3 cell = thing.Position;
                hash = PlaneShapes.Step(hash, (uint)thing.thingIDNumber);
                hash = PlaneShapes.Step(hash, (uint)(cell.x * 4099 + cell.z));
                hash = PlaneShapes.Step(hash, (uint)(thing.Rotation.AsInt | (item.sides << 4) | (item.panels ? 256 : 0) | (item.top ? 512 : 0) | (item.upper ? 1024 : 0)));
                hash = PlaneShapes.Step(hash, (uint)(item.slide * 100000f));
                hash = PlaneShapes.Step(hash, (uint)(item.amounts.moss | (item.amounts.grime << 8) | (item.amounts.rust << 16)) | ((uint)item.amounts.soot << 24));
                hash = PlaneShapes.Step(hash, item.amounts.dust);
                hash = PlaneShapes.Step(hash, (uint)(item.other.moss | (item.other.grime << 8) | (item.other.rust << 16)) | ((uint)item.other.dust << 24));
                hash = PlaneShapes.Step(hash, (uint)(item.amounts.ivy | (item.other.ivy << 8) | (item.other.soot << 16)) | (OverlayMaterials.IsRimOnly(thing.def) ? 1u << 24 : 0u));
                hash = PlaneShapes.Step(hash, (uint)item.material.GetHashCode());
                if (item.panels) continue;
                if (item.top)
                {
                    hash = PlaneShapes.Step(hash, (uint)(int)(item.turret.angle * 8f));
                    hash = PlaneShapes.Step(hash, (uint)(int)(item.turret.at.x * 256f));
                    hash = PlaneShapes.Step(hash, (uint)(int)(item.turret.at.z * 256f));
                    continue;
                }
                hash = PlaneShapes.Step(hash, (uint)(int)(item.plane.at.x * 256f));
                hash = PlaneShapes.Step(hash, (uint)(int)(item.plane.at.z * 256f));
            }
            return hash;
        }

        internal bool Built
        {
            get { return built; }
        }

        internal bool Changed(ulong now, int frame, bool mayWait)
        {
            if (built && now == signature) return false;
            if (built && mayWait && frame >= builtAt && frame - builtAt < HoldFrames) return false;
            return true;
        }

        internal void Rebuild(List<RealtimeItem> items, MapDrawLayer layer, Map map, ulong now, int frame, RealtimeSurvey survey)
        {
            for (int i = 0; i < used.Count; i++) used[i].Clear(MeshParts.All);
            used.Clear();
            drawn.Clear();

            for (int i = 0; i < items.Count; i++)
            {
                RealtimeItem item = items[i];
                if (item.group != 0) continue;
                LayerSubMesh sub = layer.GetSubMesh(item.material);
                if (sub == null) continue;
                if (!used.Contains(sub))
                {
                    sub.Clear(MeshParts.All);
                    used.Add(sub);
                }
                int verts = sub.verts.Count, uvs = sub.uvs.Count, colors = sub.colors.Count, tris = sub.tris.Count;
                try
                {
                    if (item.panels) AddPanels(sub, item);
                    else if (item.top) AddTop(sub, item);
                    else AddPicture(sub, item);
                }
                catch (Exception e)
                {
                    sub.verts.RemoveRange(verts, sub.verts.Count - verts);
                    sub.uvs.RemoveRange(uvs, sub.uvs.Count - uvs);
                    sub.colors.RemoveRange(colors, sub.colors.Count - colors);
                    sub.tris.RemoveRange(tris, sub.tris.Count - tris);
                    survey.Fail(item.thing, e);
                }
            }

            IntVec3 extent = map.Size;
            Bounds bounds = new CellRect(0, 0, extent.x, extent.z).ToBounds();
            for (int i = 0; i < used.Count; i++)
            {
                LayerSubMesh sub = used[i];
                if (sub.verts.Count == 0) continue;
                sub.FinalizeMesh(MeshParts.All);
                sub.mesh.bounds = bounds;
                drawn.Add(sub);
            }
            signature = now;
            built = true;
            builtAt = frame;
            rebuilds++;
        }

        internal int Draw()
        {
            int quads = 0;
            for (int i = 0; i < drawn.Count; i++)
            {
                LayerSubMesh sub = drawn[i];
                if (sub.material == null || sub.mesh == null) continue;
                Graphics.DrawMesh(sub.mesh, Matrix4x4.identity, sub.material, 0);
                quads += sub.verts.Count / 4;
            }
            return quads;
        }

        private static void AddPicture(LayerSubMesh sub, RealtimeItem item)
        {
            Graphic graphic = item.plane.graphic;
            Rot4 rotation = item.plane.rot;
            PlaneShapes.Plane plane = PlaneShapes.Of(graphic.MeshAt(rotation));
            if (plane == null) return;
            Quaternion turn = graphic.QuatFromRot(rotation);
            if (graphic.data != null && graphic.data.addTopAltitudeBias) turn *= Quaternion.Euler(Vector3.left * 2f);
            Vector3 at = item.plane.at + graphic.DrawOffset(rotation);
            at.y += OverlayMaterials.YOffset;

            var color = OverlayMaterials.ColorOf(item.amounts);
            var beyond = OverlayMaterials.ColorOf(item.other);
            float dusty = OverlayMaterials.DustShift(item.amounts, item.other) + OverlayMaterials.LookShift(item.thing.def);
            bool faces = item.door != null;
            bool upDown = item.door != null && item.door.Rotation.IsVertical;
            Vector3 middle = item.door != null ? item.door.DrawPos : at;
            int first = sub.verts.Count;
            for (int k = 0; k < plane.verts.Length; k++)
            {
                Vector3 corner = at + turn * plane.verts[k];
                sub.verts.Add(corner);
                Vector2 uv = plane.uvs[k];
                sub.uvs.Add(new Vector3(uv.x, uv.y + dusty, 0f));
                if (faces)
                {
                    bool plus = upDown ? corner.z > middle.z : corner.x > middle.x;
                    sub.colors.Add(plus ? color : beyond);
                }
                else
                {
                    sub.colors.Add(color);
                }
            }
            for (int t = 0; t < plane.tris.Length; t++) sub.tris.Add(first + plane.tris[t]);
        }

        private static void AddTop(LayerSubMesh sub, RealtimeItem item)
        {
            PlaneShapes.Plane plane = PlaneShapes.Of(MeshPool.plane10);
            if (plane == null) return;
            Quaternion turn = item.turret.angle.ToQuat();
            float size = item.turret.size;
            Vector3 at = item.turret.at;
            at.y += OverlayMaterials.YOffset;
            float ride = 2f * (1 + (int)(Hash.Mix(item.thing.thingIDNumber, 7919) % 100U));
            var color = OverlayMaterials.ColorOf(item.amounts);
            float dusty = OverlayMaterials.DustShift(item.amounts) + OverlayMaterials.LookShift(item.thing.def);
            int first = sub.verts.Count;
            for (int k = 0; k < plane.verts.Length; k++)
            {
                Vector3 corner = plane.verts[k];
                sub.verts.Add(at + turn * new Vector3(corner.x * size, corner.y, corner.z * size));
                Vector2 uv = plane.uvs[k];
                sub.uvs.Add(new Vector3(uv.x + ride, uv.y + dusty, 0f));
                sub.colors.Add(color);
            }
            for (int t = 0; t < plane.tris.Length; t++) sub.tris.Add(first + plane.tris[t]);
        }

        private static void AddPanels(LayerSubMesh sub, RealtimeItem item)
        {
            Building_Door door = item.door;
            float altitude = (item.upper ? DoorFacts.UpperAltitude : AltitudeLayer.DoorMoveable.AltitudeFor()) + DoorFacts.PanelLift(door) + OverlayMaterials.YOffset;
            Rot4 rotation = door.Rotation;
            Quaternion turn = rotation.AsQuat;
            Rot4 across = rotation;
            across.Rotate(RotationDirection.Clockwise);
            IntVec2 size = door.def.size;
            float wide, deep;
            Vector3 shift;
            DoorFacts.PanelPlace(door, item.panelWidth, out wide, out deep, out shift);
            Vector3 push = across.AsQuat * new Vector3(0f, 0f, size.x * item.slide);
            Vector3 middle = door.DrawPos + shift;
            middle.y = altitude;
            bool upDown = rotation.IsVertical;
            for (int panel = 0; panel < 2; panel++)
            {
                Vector3 at = panel == 0 ? middle - push : middle + push;
                float ride = 2f * (1 + (int)(Hash.Mix(door.thingIDNumber, 7717 + panel + (item.upper ? 2 : 0)) % 100U));
                var color = OverlayMaterials.ColorOf(item.amounts);
                var beyond = OverlayMaterials.ColorOf(item.other);
                float dusty = OverlayMaterials.DustShift(item.amounts, item.other) + OverlayMaterials.LookShift(item.thing.def);
                for (int strip = 0; strip < 3; strip++)
                {
                    int first = sub.verts.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float cx = k < 2 ? -0.5f : 0.5f;
                        int row = k == 1 || k == 2 ? strip + 1 : strip;
                        float cz = PlaneShapes.Rows[row];
                        Vector3 corner = turn * new Vector3(cx * wide, 0f, cz * deep);
                        Vector3 toward = turn * new Vector3(0f, 0f, row < 2 ? -1f : 1f);
                        bool plus = upDown ? toward.z > 0f : toward.x > 0f;
                        sub.verts.Add(at + corner);
                        float u = cx + 0.5f;
                        sub.uvs.Add(new Vector3((panel == 0 ? u : 1f - u) + ride, cz + 0.5f + dusty, 0f));
                        sub.colors.Add(plus ? color : beyond);
                    }
                    sub.tris.Add(first);
                    sub.tris.Add(first + 1);
                    sub.tris.Add(first + 2);
                    sub.tris.Add(first);
                    sub.tris.Add(first + 2);
                    sub.tris.Add(first + 3);
                }
            }
        }
    }
}
