using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Sources;

namespace Weathering.Render
{
    internal static class RealtimeParts
    {
        internal static int Draw(List<RealtimeItem> items, int frame, RealtimeSurvey survey, ref int quads)
        {
            int moved = 0;
            for (int i = 0; i < items.Count; i++)
            {
                RealtimeItem item = items[i];
                if (item.group != 1) continue;
                try
                {
                    if (item.panels) quads += Panels(item, frame);
                    else if (item.top) quads += Top(item, frame);
                    else if (item.moving) quads += Loose(item, frame);
                    moved++;
                }
                catch (Exception e)
                {
                    survey.Fail(item.thing, e);
                }
            }
            return moved;
        }

        internal static ulong Key(ulong kind, Color32 color, Color32 beyond, int ride, float dusty, int flags)
        {
            ulong hash = PlaneShapes.Step(1469598103934665603UL ^ kind, (uint)(color.r | (color.g << 8) | (color.b << 16) | (color.a << 24)));
            hash = PlaneShapes.Step(hash, (uint)(beyond.r | (beyond.g << 8) | (beyond.b << 16) | (beyond.a << 24)));
            hash = PlaneShapes.Step(hash, (uint)ride);
            hash = PlaneShapes.Step(hash, (uint)(int)(dusty * 4f));
            return PlaneShapes.Step(hash, (uint)flags);
        }

        private static int Top(RealtimeItem item, int frame)
        {
            PlaneShapes.Plane plane = PlaneShapes.Of(MeshPool.plane10);
            if (plane == null) return 0;
            var color = OverlayMaterials.ColorOf(item.amounts);
            float dusty = OverlayMaterials.DustShift(item.amounts) + OverlayMaterials.LookShift(item.thing.def);
            int number = 1 + (int)(Hash.Mix(item.thing.thingIDNumber, 7919) % 100U);
            Mesh mesh = PlaneMesh(plane, Key(1UL, color, color, number, dusty, 0), frame, number, dusty, color);
            if (mesh == null) return 0;
            Vector3 at = item.turret.at;
            at.y += OverlayMaterials.YOffset;
            float size = item.turret.size;
            Graphics.DrawMesh(mesh, Matrix4x4.TRS(at, item.turret.angle.ToQuat(), new Vector3(size, 1f, size)), item.material, 0);
            return 1;
        }

        internal static Mesh PlaneMesh(PlaneShapes.Plane plane, ulong key, int frame, int number, float dusty, Color32 color)
        {
            Mesh mesh;
            if (PartMeshes.TryGet(key, frame, out mesh)) return mesh;
            if (!PartMeshes.MayMake(frame)) return null;
            int count = plane.verts.Length;
            var verts = new Vector3[count];
            var uvs = new Vector3[count];
            var colors = new Color32[count];
            for (int k = 0; k < count; k++)
            {
                verts[k] = plane.verts[k];
                uvs[k] = new Vector3(plane.uvs[k].x + 2f * number, plane.uvs[k].y + dusty, 0f);
                colors[k] = color;
            }
            return PartMeshes.Add(key, frame, verts, uvs, colors, (int[])plane.tris.Clone());
        }

        private static int Loose(RealtimeItem item, int frame)
        {
            bool mirrored = item.free.mirrored;
            PlaneShapes.Plane plane = PlaneShapes.Of(mirrored ? MeshPool.plane10Flip : MeshPool.plane10);
            if (plane == null) return 0;
            var color = OverlayMaterials.ColorOf(item.amounts);
            float dusty = OverlayMaterials.DustShift(item.amounts) + OverlayMaterials.LookShift(item.thing.def);
            int number = 1 + (int)(Hash.Mix(item.thing.thingIDNumber, 8101 + item.index) % 100U);
            Mesh mesh = PlaneMesh(plane, Key(mirrored ? 7UL : 6UL, color, color, number, dusty, 0), frame, number, dusty, color);
            if (mesh == null) return 0;
            Matrix4x4 matrix = item.free.matrix;
            matrix.m13 += OverlayMaterials.YOffset;
            Graphics.DrawMesh(mesh, matrix, item.material, 0);
            return 1;
        }

        private static int Panels(RealtimeItem item, int frame)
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
            Vector3 low = turn * new Vector3(0f, 0f, -1f), high = turn * new Vector3(0f, 0f, 1f);
            bool lowPlus = upDown ? low.z > 0f : low.x > 0f;
            bool highPlus = upDown ? high.z > 0f : high.x > 0f;
            var color = OverlayMaterials.ColorOf(item.amounts);
            var beyond = OverlayMaterials.ColorOf(item.other);
            float dusty = OverlayMaterials.DustShift(item.amounts, item.other) + OverlayMaterials.LookShift(item.thing.def);
            var scale = new Vector3(wide, 1f, deep);
            int quads = 0;
            for (int panel = 0; panel < 2; panel++)
            {
                int number = 1 + (int)(Hash.Mix(door.thingIDNumber, 7717 + panel + (item.upper ? 2 : 0)) % 100U);
                ulong key = Key(2UL + (ulong)panel + (item.upper ? 2UL : 0UL), color, beyond, number, dusty, (lowPlus ? 1 : 0) | (highPlus ? 2 : 0));
                Mesh mesh;
                if (!PartMeshes.TryGet(key, frame, out mesh))
                {
                    if (!PartMeshes.MayMake(frame)) continue;
                    var verts = new Vector3[12];
                    var uvs = new Vector3[12];
                    var colors = new Color32[12];
                    var tris = new int[18];
                    for (int strip = 0; strip < 3; strip++)
                    {
                        int first = strip * 4;
                        for (int k = 0; k < 4; k++)
                        {
                            float cx = k < 2 ? -0.5f : 0.5f;
                            int row = k == 1 || k == 2 ? strip + 1 : strip;
                            float cz = PlaneShapes.Rows[row];
                            float u = cx + 0.5f;
                            verts[first + k] = new Vector3(cx, 0f, cz);
                            uvs[first + k] = new Vector3((panel == 0 ? u : 1f - u) + 2f * number, cz + 0.5f + dusty, 0f);
                            colors[first + k] = (row < 2 ? lowPlus : highPlus) ? color : beyond;
                        }
                        int t = strip * 6;
                        tris[t] = first;
                        tris[t + 1] = first + 1;
                        tris[t + 2] = first + 2;
                        tris[t + 3] = first;
                        tris[t + 4] = first + 2;
                        tris[t + 5] = first + 3;
                    }
                    mesh = PartMeshes.Add(key, frame, verts, uvs, colors, tris);
                }
                Graphics.DrawMesh(mesh, Matrix4x4.TRS(panel == 0 ? middle - push : middle + push, turn, scale), item.material, 0);
                quads += 3;
            }
            return quads;
        }
    }
}
