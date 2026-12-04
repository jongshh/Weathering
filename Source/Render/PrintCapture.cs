using System.Collections.Generic;
using Verse;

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
        }
    }
}
