namespace Weathering.Core
{
    internal struct WeatherInput
    {
        public bool nowRain, nowSand, nowFoul;
        public bool lastRain, lastSand, lastFoul;
        public int ageTicks;
    }

    internal struct Aftermath
    {
        public byte rain;
        public byte sand;
        public byte foul;

        public bool Any { get { return rain != 0 || sand != 0 || foul != 0; } }

        public int Packed { get { return rain | (sand << 4) | (foul << 8); } }
    }

    internal static class WeatherRule
    {
        internal const float WindowDays = 2f;
        internal const int Steps = 4;

        internal const float RustGain = 0.5f;
        internal const float DustGain = 0.6f;
        internal const float StainGain = 0.4f;

        internal static Aftermath Read(WeatherInput input)
        {
            return new Aftermath
            {
                rain = Level(input.nowRain, input.lastRain, input.ageTicks),
                sand = Level(input.nowSand, input.lastSand, input.ageTicks),
                foul = Level(input.nowFoul, input.lastFoul, input.ageTicks),
            };
        }

        internal static byte Level(bool now, bool last, int ageTicks)
        {
            if (now) return Steps;
            if (!last) return 0;
            float window = WindowDays * Schedule.TicksPerDay;
            if (ageTicks < 0) ageTicks = 0;
            float left = 1f - ageTicks / window;
            if (!(left > 0f)) return 0;
            int level = (int)(left * Steps) + 1;
            return (byte)(level > Steps ? Steps : level);
        }

        internal static Amounts Apply(Amounts amounts, Aftermath weather)
        {
            if (!weather.Any) return amounts;
            amounts.rust = Gain(amounts.rust, RustGain, weather.rain);
            amounts.dust = Gain(amounts.dust, DustGain, weather.sand);
            amounts.grime = Gain(amounts.grime, StainGain, weather.foul);
            return amounts;
        }

        private static byte Gain(byte amount, float gain, int level)
        {
            if (amount == 0 || level <= 0) return amount;
            float value = amount * (1f + gain * level / Steps) + 0.5f;
            return (byte)(value >= 255f ? 255 : (int)value);
        }
    }
}
