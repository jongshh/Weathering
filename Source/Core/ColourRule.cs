namespace Weathering.Core
{
    internal static class ColourRule
    {
        internal const float Most = 1.5f;

        internal static float[] Adjust(float[] colour, float density, float vivid)
        {
            density = Limit(density);
            vivid = Limit(vivid);
            float grey = 0.299f * colour[0] + 0.587f * colour[1] + 0.114f * colour[2];
            return new[]
            {
                Unit(grey + (colour[0] - grey) * vivid),
                Unit(grey + (colour[1] - grey) * vivid),
                Unit(grey + (colour[2] - grey) * vivid),
                Unit(colour[3] * density),
            };
        }

        private static float Limit(float value)
        {
            if (!(value > 0f)) return 0f;
            return value > Most ? Most : value;
        }

        private static float Unit(float value)
        {
            return value < 0f ? 0f : value > 1f ? 1f : value;
        }
    }
}
