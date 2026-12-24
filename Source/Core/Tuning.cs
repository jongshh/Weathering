namespace Weathering.Core
{
    internal sealed class Tuning
    {
        internal static Tuning Current = new Tuning();
        internal static int Version;

        public float[] stampMossColor = { 0.31f, 0.41f, 0.19f, 0.96f };
        public float[] stampGrimeColor = { 0.10f, 0.08f, 0.06f, 0.42f };
        public float[] stampRustColor = { 0.50f, 0.27f, 0.13f, 0.88f };
        public float[] stampSootColor = { 0.06f, 0.055f, 0.05f, 0.72f };
        public float[] stampDustColor = { 0.74f, 0.65f, 0.48f, 0.62f };
        public float[] stampIvyColor = { 0.54f, 0.61f, 0.325f, 0.96f };

        public float rustBlend = 0.22f;

        public bool enabled = true;
        public bool moss = true;
        public bool grime = true;
        public bool soot = true;
        public bool rust = true;
        public bool dust = true;
        public bool ivy;
        public float ivyStrength = 1f;
        public float mossStrength = 1f;
        public float grimeStrength = 1f;
        public float sootStrength = 1f;
        public float rustStrength = 1f;
        public float dustStrength = 1f;

        internal const int DustStyles = 2;
        public int dustStyle;

        internal const int MossStyles = 2;
        public int mossStyle;

        internal const int MarkStyles = 2;
        public int markStyle;
        public int softStyle;

        public bool floorSeams;

        public bool keepIvy;

        public bool floorOwned = true;
        public bool floorOthers = true;
        public float floorAmount = 1f;

        public bool wallBands;

        public float[] materialMoss = (float[])MaterialRule.DefaultMoss.Clone();
        public float[] materialGrime = (float[])MaterialRule.DefaultGrime.Clone();
        public float[] materialDust = (float[])MaterialRule.DefaultDust.Clone();
        public float materialRust = MaterialRule.DefaultRust;

        public bool placeSky = true;
        public bool placeIndoor = true;
        public bool placeSpace = true;
        public bool placeUnderground = true;
        public bool playerOwned = true;
        public bool freshStart;

        public bool looseChunks;
        public bool looseBones;

        internal const float SpeedMost = 2f;
        public float outdoorSpeed = 1f;
        public float indoorSpeed = 1f;

        public float cap = 1f;
        public float settlementDaysMin = 30f;
        public float settlementDaysMax = 120f;

        public float updateDays = 15f;

        public float daysToFull = 120f;

        internal static void Set(Tuning next)
        {
            Current = next;
            Version++;
        }
    }
}
