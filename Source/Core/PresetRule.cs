namespace Weathering.Core
{
    internal struct PresetValues
    {
        internal float cap;
        internal bool ivy;
        internal float ivyStrength;
        internal bool floorOwned, floorOthers;
        internal float floorAmount;
        internal float hideFarZoom;
    }

    internal static class PresetRule
    {
        internal const int Own = -1, Gentle = 0, Plain = 1, Fast = 2, Count = 3;

        internal static PresetValues Of(int preset)
        {
            var values = new PresetValues
            {
                cap = 1f,
                ivy = true,
                ivyStrength = 1.5f,
                floorOwned = false,
                floorOthers = true,
                floorAmount = FloorRule.SeamsMostly,
                hideFarZoom = 36f,
            };
            if (preset == Gentle)
            {
                values.cap = 0.5f;
                values.ivyStrength = 1f;
            }
            else if (preset == Fast)
            {
                values.ivy = false;
                values.floorOthers = false;
                values.hideFarZoom = 24f;
            }
            return values;
        }

        internal static int Match(PresetValues values)
        {
            for (int preset = 0; preset < Count; preset++)
            {
                PresetValues of = Of(preset);
                if (Same(values.cap, of.cap) && values.ivy == of.ivy && Same(values.ivyStrength, of.ivyStrength)
                    && values.floorOwned == of.floorOwned && values.floorOthers == of.floorOthers
                    && Same(values.floorAmount, of.floorAmount) && Same(values.hideFarZoom, of.hideFarZoom)) return preset;
            }
            return Own;
        }

        private static bool Same(float a, float b)
        {
            float off = a - b;
            return off < 0.001f && off > -0.001f;
        }
    }
}
