using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using Weathering.Sources;

namespace Weathering.Render
{
    internal sealed class PrintCapture
    {
        private const int MaxSubMeshes = 128;

        private SectionLayer_Weathering scratch;

        internal List<LayerSubMesh> Capture(Section section, Thing thing)
        {
            if (scratch != null && scratch.subMeshes.Count > MaxSubMeshes) Dispose();
            if (scratch == null) scratch = new SectionLayer_Weathering(section);

            List<LayerSubMesh> meshes = scratch.subMeshes;
            for (int i = 0; i < meshes.Count; i++)
            {
                LayerSubMesh mesh = meshes[i];
                if (mesh.verts.Count == 0) continue;
                mesh.verts.Clear();
                mesh.tris.Clear();
                mesh.uvs.Clear();
                mesh.colors.Clear();
            }

            thing.Graphic.Print(scratch, thing, 0f);
            return meshes;
        }

        internal List<LayerSubMesh> CaptureOwn(Section section, Thing thing)
        {
            if (scratch != null && scratch.subMeshes.Count > MaxSubMeshes) Dispose();
            if (scratch == null) scratch = new SectionLayer_Weathering(section);
            Clear(scratch);
            thing.Print(scratch);
            return scratch.subMeshes;
        }

        private SectionLayer_Weathering aside;

        internal List<LayerSubMesh> Others(Section section, Building building)
        {
            if (aside != null && aside.subMeshes.Count > MaxSubMeshes)
            {
                aside.Dispose();
                aside = null;
            }
            if (aside == null) aside = new SectionLayer_Weathering(section);
            Clear(aside);
            List<ThingComp> comps = building.AllComps;
            if (comps != null)
                for (int i = 0; i < comps.Count; i++) comps[i].PostPrintOnto(aside);
            Map map = building.Map;
            foreach (IntVec3 cell in building.OccupiedRect())
            {
                if (!cell.InBounds(map)) continue;
                List<Thing> here = map.thingGrid.ThingsListAtFast(cell);
                for (int i = 0; i < here.Count; i++)
                {
                    Thing other = here[i];
                    if (other == building || other.def.category != ThingCategory.Item) continue;
                    Graphic graphic = other.Graphic;
                    if (graphic != null) graphic.Print(aside, other, 0f);
                }
            }
            return aside.subMeshes;
        }

        internal List<LayerSubMesh> CompParts(Section section, ThingWithComps thing)
        {
            List<ThingComp> comps = thing.AllComps;
            if (comps == null) return null;
            int first = -1;
            for (int i = 0; i < comps.Count && first < 0; i++)
                if (PrintFacts.CompPrints(comps[i].GetType())) first = i;
            if (first < 0) return null;
            if (aside != null && aside.subMeshes.Count > MaxSubMeshes)
            {
                aside.Dispose();
                aside = null;
            }
            if (aside == null) aside = new SectionLayer_Weathering(section);
            Clear(aside);
            for (int i = first; i < comps.Count; i++)
                if (PrintFacts.CompPrints(comps[i].GetType())) comps[i].PostPrintOnto(aside);
            return aside.subMeshes;
        }

        private SectionLayer_Weathering printed;

        internal const ulong SignStart = 1469598103934665603UL;

        internal ulong PrintedSign(Section section, Thing thing)
        {
            if (printed != null && printed.subMeshes.Count > MaxSubMeshes)
            {
                printed.Dispose();
                printed = null;
            }
            if (printed == null) printed = new SectionLayer_Weathering(section);
            Clear(printed);
            thing.Print(printed);
            ulong sign = SignStart;
            List<LayerSubMesh> meshes = printed.subMeshes;
            for (int i = 0; i < meshes.Count; i++)
            {
                List<Vector3> verts = meshes[i].verts;
                for (int v = 0; v < verts.Count; v++)
                {
                    Vector3 at = verts[v];
                    sign = (sign ^ (uint)BitConverter.SingleToInt32Bits(at.x)) * 1099511628211UL;
                    sign = (sign ^ (uint)BitConverter.SingleToInt32Bits(at.y)) * 1099511628211UL;
                    sign = (sign ^ (uint)BitConverter.SingleToInt32Bits(at.z)) * 1099511628211UL;
                }
            }
            return sign;
        }

        internal ulong Follow(Section section, Thing thing)
        {
            ulong sign = PrintedSign(section, thing);
            List<LayerSubMesh> plain = scratch.subMeshes, real = printed.subMeshes;
            for (int i = 0; i < plain.Count; i++)
            {
                LayerSubMesh from = plain[i];
                int count = from.verts.Count;
                if (count == 0 || from.uvs.Count != count) continue;
                LayerSubMesh to = null;
                for (int j = 0; j < real.Count && to == null; j++)
                    if (real[j].material == from.material) to = real[j];
                if (to == null || to.verts.Count < count || to.uvs.Count < count) continue;
                bool same = true;
                for (int k = 0; k < count && same; k++) same = to.uvs[k] == from.uvs[k];
                if (!same) continue;
                for (int k = 0; k < count; k++) from.verts[k] = to.verts[k];
                int corners = from.tris.Count;
                bool within = to.tris.Count >= corners;
                for (int k = 0; k < corners && within; k++) within = to.tris[k] >= 0 && to.tris[k] < count;
                if (within)
                    for (int k = 0; k < corners; k++) from.tris[k] = to.tris[k];
            }
            return sign;
        }

        private static void Clear(SectionLayer_Weathering layer)
        {
            List<LayerSubMesh> meshes = layer.subMeshes;
            for (int i = 0; i < meshes.Count; i++)
            {
                LayerSubMesh mesh = meshes[i];
                if (mesh.verts.Count == 0) continue;
                mesh.verts.Clear();
                mesh.tris.Clear();
                mesh.uvs.Clear();
                mesh.colors.Clear();
            }
        }

        internal void Dispose()
        {
            if (scratch != null) scratch.Dispose();
            scratch = null;
            if (aside != null) aside.Dispose();
            aside = null;
            if (printed != null) printed.Dispose();
            printed = null;
        }
    }
}
