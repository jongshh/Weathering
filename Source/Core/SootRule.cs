namespace Weathering.Core
{
    internal struct SootInput
    {
        public float living;
        public float fire;
        public bool burned;
        public bool roofed;
        public int seed;
    }

    internal static class SootRule
    {
        internal const float DaysToFull = 120f;
        internal const float OpenSky = 0.5f;

        internal const float BurnedFloor = 0.8f;
        internal const float Ash = 0.6f;
        internal const float Fire = 1f;

        internal const float ReachSmall = 1.5f;
        internal const float ReachBig = 3f;
        internal const float ReachBurnedFloor = 2f;
        internal const float ReachAsh = 1.5f;
        internal const float ReachFire = 2f;
        internal const float BigHeat = 10f;
        internal const float MaxDistance = 1f + ReachBig;

        internal static float Reach(float heatPerSecond)
        {
            return heatPerSecond >= BigHeat ? ReachBig : ReachSmall;
        }

        internal static float Falloff(float distance, float reach)
        {
            if (distance <= 1f) return 1f;
            if (!(reach > 0f)) return 0f;
            float value = 1f - (distance - 1f) / reach;
            return value > 0f ? value : 0f;
        }

        internal static float Living(float falloff, float ageDays)
        {
            return falloff * AmountModel.AgeCurve(ageDays / DaysToFull);
        }

        internal const float TraceDays = 5f;

        internal static float Trace(float strength, float ageDays)
        {
            return strength * AmountModel.AgeCurve(ageDays / TraceDays);
        }

        internal static bool AshCounts(int ashTick, int surfaceTick)
        {
            return ashTick < 0 || surfaceTick < 0 || ashTick >= surfaceTick;
        }

        internal static byte Compute(SootInput input, Tuning tuning)
        {
            if (!tuning.enabled || !tuning.soot) return 0;
            float living = Clamp01(input.living);
            float fire = input.burned ? Fire : Clamp01(input.fire);
            float most = living > fire ? living : fire;
            if (most <= 0f) return 0;
            float vary = 1f - AmountModel.Variation + 2f * AmountModel.Variation * Hash.Unit(input.seed, 940);
            return Amounts.FromUnit(most * (input.roofed ? 1f : OpenSky) * vary * tuning.sootStrength);
        }

        private static float Clamp01(float value)
        {
            if (!(value > 0f)) return 0f;
            return value > 1f ? 1f : value;
        }
    }
}
