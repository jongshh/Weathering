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

        internal static float[] Climate(float[] colour, float wetness, float warmth, float dryness)
        {
            float wet = Share(wetness), warm = Share(warmth), dry = Share(dryness);
            float r = colour[0], g = colour[1], b = colour[2];
            float d = 0.55f * dry;
            r *= 1f + 0.10f * d;
            g *= 1f - 0.08f * d;
            b *= 1f - 0.28f * d;
            float lush = 0.6f * wet * warm;
            r *= 1f - 0.22f * lush;
            g *= 1f + 0.04f * lush;
            b *= 1f - 0.10f * lush;
            float cold = 0.6f * (1f - warm);
            float grey = 0.299f * r + 0.587f * g + 0.114f * b;
            r = (grey + (r - grey) * (1f - 0.35f * cold)) * (1f - 0.18f * cold);
            g = (grey + (g - grey) * (1f - 0.35f * cold)) * (1f - 0.18f * cold);
            b = (grey + (b - grey) * (1f - 0.20f * cold)) * (1f - 0.12f * cold);
            return new[] { Unit(r), Unit(g), Unit(b), colour[3] };
        }

        internal const float ColdHue = 170f / 360f, ColdTurn = 0.8f, ColdDull = 0.10f;

        internal static float[] Cold(float[] colour, float chill)
        {
            float cold = Share(chill);
            float r = colour[0], g = colour[1], b = colour[2];
            float most = r > g ? (r > b ? r : b) : (g > b ? g : b);
            float least = r < g ? (r < b ? r : b) : (g < b ? g : b);
            float spread = most - least;
            if (!(cold > 0f) || !(spread > 0.0001f)) return new[] { colour[0], colour[1], colour[2], colour[3] };
            float hue;
            if (most == r) hue = (g - b) / spread;
            else if (most == g) hue = 2f + (b - r) / spread;
            else hue = 4f + (r - g) / spread;
            hue /= 6f;
            if (hue < 0f) hue += 1f;
            float turn = ColdHue - hue;
            if (turn > 0.5f) turn -= 1f;
            else if (turn < -0.5f) turn += 1f;
            hue += turn * ColdTurn * cold;
            hue -= (float)System.Math.Floor(hue);
            float vivid = spread / most * (1f - ColdDull * cold);
            float six = hue * 6f;
            int part = (int)six;
            if (part > 5) part = 5;
            float within = six - part;
            float low = most * (1f - vivid), falling = most * (1f - vivid * within), rising = most * (1f - vivid * (1f - within));
            switch (part)
            {
                case 0: r = most; g = rising; b = low; break;
                case 1: r = falling; g = most; b = low; break;
                case 2: r = low; g = most; b = rising; break;
                case 3: r = low; g = falling; b = most; break;
                case 4: r = rising; g = low; b = most; break;
                default: r = most; g = low; b = falling; break;
            }
            return new[] { Unit(r), Unit(g), Unit(b), colour[3] };
        }

        private static float Share(float value)
        {
            if (!(value > 0f)) return 0f;
            return value > 1f ? 1f : value;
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
