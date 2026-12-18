using RimWorld;
using Verse;

namespace Weathering.Upkeep
{
    internal static class UpkeepDefs
    {
        internal const string Name = "Weathering_RestoreAppearance";
        internal const string BridgeName = "Weathering_RestoreBridge";
        internal const string AutoName = "Weathering_RestoreAppearanceAuto", AutoCellName = "Weathering_RestoreCellAuto";

        private static DesignationDef designation, bridgeDesignation, autoDesignation, autoCellDesignation;
        private static JobDef job;
        private static KeyBindingDef key;

        internal static DesignationDef Designation
        {
            get { return designation ?? (designation = DefDatabase<DesignationDef>.GetNamedSilentFail(Name)); }
        }

        internal static DesignationDef BridgeDesignation
        {
            get { return bridgeDesignation ?? (bridgeDesignation = DefDatabase<DesignationDef>.GetNamedSilentFail(BridgeName)); }
        }

        internal static DesignationDef AutoDesignation
        {
            get { return autoDesignation ?? (autoDesignation = DefDatabase<DesignationDef>.GetNamedSilentFail(AutoName)); }
        }

        internal static DesignationDef AutoCellDesignation
        {
            get { return autoCellDesignation ?? (autoCellDesignation = DefDatabase<DesignationDef>.GetNamedSilentFail(AutoCellName)); }
        }

        internal static bool Ordered(Thing thing)
        {
            if (thing == null || !thing.Spawned) return false;
            DesignationManager designations = thing.Map.designationManager;
            DesignationDef def = Designation, auto = AutoDesignation;
            return def != null && designations.DesignationOn(thing, def) != null || auto != null && designations.DesignationOn(thing, auto) != null;
        }

        internal static bool OrderedCell(Map map, IntVec3 cell)
        {
            if (map == null) return false;
            DesignationManager designations = map.designationManager;
            DesignationDef def = BridgeDesignation, auto = AutoCellDesignation;
            return def != null && designations.DesignationAt(cell, def) != null || auto != null && designations.DesignationAt(cell, auto) != null;
        }

        internal static JobDef Job
        {
            get { return job ?? (job = DefDatabase<JobDef>.GetNamedSilentFail(Name)); }
        }

        internal static KeyBindingDef Key
        {
            get { return key ?? (key = DefDatabase<KeyBindingDef>.GetNamedSilentFail(Name)); }
        }
    }

    internal static class UpkeepSwitch
    {
        internal static bool Enabled = true;
    }
}
