using RimWorld;
using Verse;

namespace Weathering.Upkeep
{
    internal static class UpkeepDefs
    {
        internal const string Name = "Weathering_RestoreAppearance";
        internal const string BridgeName = "Weathering_RestoreBridge";

        private static DesignationDef designation, bridgeDesignation;
        private static JobDef job;

        internal static DesignationDef Designation
        {
            get { return designation ?? (designation = DefDatabase<DesignationDef>.GetNamedSilentFail(Name)); }
        }

        internal static DesignationDef BridgeDesignation
        {
            get { return bridgeDesignation ?? (bridgeDesignation = DefDatabase<DesignationDef>.GetNamedSilentFail(BridgeName)); }
        }

        internal static JobDef Job
        {
            get { return job ?? (job = DefDatabase<JobDef>.GetNamedSilentFail(Name)); }
        }
    }

    internal static class UpkeepSwitch
    {
        internal static bool Enabled = true;
    }
}
