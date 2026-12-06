using RimWorld;
using UnityEngine;
using Verse;

namespace Weathering.Upkeep
{
    internal abstract class Designator_RestoreZone : Designator_Cells
    {
        private readonly bool expand;

        protected Designator_RestoreZone(bool expand)
        {
            this.expand = expand;
            soundDragSustain = expand ? SoundDefOf.Designate_DragAreaAdd : SoundDefOf.Designate_DragAreaDelete;
            soundDragChanged = expand ? SoundDefOf.Designate_DragZone_Changed : null;
            soundSucceeded = expand ? SoundDefOf.Designate_ZoneAdd : SoundDefOf.Designate_ZoneDelete;
            useMouseIcon = true;
        }

        public override bool DragDrawMeasurements
        {
            get { return true; }
        }

        public override DrawStyleCategoryDef DrawStyleCategory
        {
            get { return DrawStyleCategoryDefOf.Areas; }
        }

        public override bool Visible
        {
            get { return UpkeepSwitch.Enabled && AutoRestore.Mode == AutoRestore.Zone; }
        }

        private RestoreZone Zone
        {
            get
            {
                MapComponent_WeatheringUpkeep component = MapComponent_WeatheringUpkeep.For(Map);
                return component != null ? component.Zone : null;
            }
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 c)
        {
            Map map = Map;
            if (map == null || !c.InBounds(map)) return false;
            RestoreZone zone = Zone;
            if (zone == null) return false;
            return zone.Has(c) != expand;
        }

        public override void DesignateSingleCell(IntVec3 c)
        {
            RestoreZone zone = Zone;
            if (zone != null) zone.Set(c, expand);
        }

        public override void SelectedUpdate()
        {
            GenUI.RenderMouseoverBracket();
            RestoreZone zone = Zone;
            if (zone != null) zone.MarkForDraw();
        }
    }

    internal sealed class Designator_RestoreZoneExpand : Designator_RestoreZone
    {
        public Designator_RestoreZoneExpand() : base(true)
        {
            defaultLabel = "WX_RestoreZoneExpand".Translate();
            defaultDesc = "WX_RestoreZoneExpandDesc".Translate();
            icon = ContentFinder<Texture2D>.Get("Weathering/UI/RestoreZoneExpand", true);
        }
    }

    internal sealed class Designator_RestoreZoneClear : Designator_RestoreZone
    {
        public Designator_RestoreZoneClear() : base(false)
        {
            defaultLabel = "WX_RestoreZoneClear".Translate();
            defaultDesc = "WX_RestoreZoneClearDesc".Translate();
            icon = ContentFinder<Texture2D>.Get("Weathering/UI/RestoreZoneClear", true);
        }
    }
}
