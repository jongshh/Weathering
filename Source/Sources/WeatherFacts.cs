using RimWorld;
using Verse;
using Weathering.Core;

namespace Weathering.Sources
{
    internal static class WeatherFacts
    {
        internal static WeatherInput Read(Map map)
        {
            var input = new WeatherInput();
            WeatherManager weather = map != null ? map.weatherManager : null;
            if (weather == null) return input;
            Kind(weather.curWeather, out input.nowRain, out input.nowSand, out input.nowFoul);
            Kind(weather.lastWeather, out input.lastRain, out input.lastSand, out input.lastFoul);
            input.ageTicks = weather.curWeatherAge;
            return input;
        }

        private static void Kind(WeatherDef def, out bool rain, out bool sand, out bool foul)
        {
            rain = def != null && def.rainRate > 0f && def.snowRate <= 0f;
            sand = def != null && def.sandRate > 0f;
            foul = rain && (def.doToxicBuildup || def.defName == "BloodRain");
        }
    }
}
