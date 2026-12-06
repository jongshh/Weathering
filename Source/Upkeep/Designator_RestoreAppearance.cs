using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Weathering.Render;

namespace Weathering.Upkeep
{
    internal sealed class Designator_RestoreAppearance : Designator
    {
        public Designator_RestoreAppearance()
        {
            defaultLabel = "WX_RestoreAppearance".Translate();
            defaultDesc = "WX_RestoreAppearanceDesc".Translate();
            icon = ContentFinder<Texture2D>.Get("Weathering/UI/RestoreAppearance", true);
            soundDragSustain = SoundDefOf.Designate_DragStandard;
            soundDragChanged = SoundDefOf.Designate_DragStandard_Changed;
            useMouseIcon = true;
            soundSucceeded = SoundDefOf.Designate_Claim;
            hotKey = UpkeepDefs.Key;
        }

        protected override DesignationDef Designation
        {
            get { return UpkeepDefs.Designation; }
        }

        public override DrawStyleCategoryDef DrawStyleCategory
        {
            get { return DrawStyleCategoryDefOf.Orders; }
        }

        public override bool Visible
        {
            get { return UpkeepSwitch.Enabled && UpkeepDefs.Designation != null; }
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 c)
        {
            Map map = Map;
            if (map == null || !c.InBounds(map) || c.Fogged(map)) return false;
            List<Thing> here = map.thingGrid.ThingsListAt(c);
            for (int i = 0; i < here.Count; i++)
                if (CanDesignateThing(here[i]).Accepted) return true;
            if (CanDesignateBridge(map, c)) return true;
            return "WX_RestoreNothing".Translate();
        }

        private static bool CanDesignateBridge(Map map, IntVec3 c)
        {
            DesignationDef def = UpkeepDefs.BridgeDesignation;
            if (!UpkeepSwitch.Enabled || def == null) return false;
            TerrainDef foundation = map.terrainGrid.FoundationAt(c);
            if (foundation == null || !foundation.bridge) return false;
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null || !driver.MarkedCells.Contains(map.cellIndices.CellToIndex(c))) return false;
            return map.designationManager.DesignationAt(c, def) == null;
        }

        public override AcceptanceReport CanDesignateThing(Thing t)
        {
            var building = t as Building;
            Map map = Map;
            DesignationDef def = Designation;
            if (!UpkeepSwitch.Enabled || building == null || map == null || def == null || !building.Spawned || building.Map != map) return false;
            if (building.Position.Fogged(map)) return false;
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null || !driver.Marked.Contains(building.thingIDNumber)) return false;
            if (map.designationManager.DesignationOn(building, def) != null) return false;
            return true;
        }

        public override void DesignateSingleCell(IntVec3 c)
        {
            Map map = Map;
            List<Thing> here = map.thingGrid.ThingsListAt(c);
            for (int i = 0; i < here.Count; i++)
                if (CanDesignateThing(here[i]).Accepted) DesignateThing(here[i]);
            if (CanDesignateBridge(map, c)) map.designationManager.AddDesignation(new Designation(c, UpkeepDefs.BridgeDesignation, null));
        }

        public override void DesignateThing(Thing t)
        {
            Map.designationManager.AddDesignation(new Designation(t, Designation, null));
        }

        public override void SelectedUpdate()
        {
            GenUI.RenderMouseoverBracket();
        }
    }
}
