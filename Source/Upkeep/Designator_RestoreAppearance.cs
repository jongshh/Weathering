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
            if (CanDesignateGround(map, c)) return true;
            return "WX_RestoreNothing".Translate();
        }

        internal static bool CanDesignateGround(Map map, IntVec3 c)
        {
            DesignationDef def = UpkeepDefs.BridgeDesignation;
            if (!UpkeepSwitch.Enabled || def == null) return false;
            if (!MapComponent_WeatheringUpkeep.Restorable(map, c)) return false;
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
            if (CanDesignateGround(map, c))
            {
                MapComponent_WeatheringUpkeep.DesignatedByHand(map, c);
                map.designationManager.AddDesignation(new Designation(c, UpkeepDefs.BridgeDesignation, null));
            }
        }

        public override void DesignateThing(Thing t)
        {
            MapComponent_WeatheringUpkeep.DesignatedByHand(Map, t);
            Map.designationManager.AddDesignation(new Designation(t, Designation, null));
        }

        public override void SelectedUpdate()
        {
            GenUI.RenderMouseoverBracket();
        }

        private readonly List<IntVec3> groundCells = new List<IntVec3>();

        public override void RenderHighlight(List<IntVec3> dragCells)
        {
            DesignatorUtility.RenderHighlightOverSelectableThings(this, dragCells);
            Map map = Map;
            groundCells.Clear();
            if (map == null || dragCells == null) return;
            for (int i = 0; i < dragCells.Count; i++)
            {
                IntVec3 c = dragCells[i];
                if (c.InBounds(map) && !c.Fogged(map) && CanDesignateGround(map, c)) groundCells.Add(c);
            }
            if (groundCells.Count > 0) DesignatorUtility.RenderHighlightOverSelectableCells(this, groundCells);
        }
    }
}
