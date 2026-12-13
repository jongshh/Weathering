using System.Collections.Generic;
using Verse;
using Weathering.Core;
using Weathering.Render;
using Weathering.Sources;

namespace Weathering.Upkeep
{
    internal static class BenchUse
    {
        internal static bool Enabled;

        internal static int Looks, Moved;

        private static readonly List<Building> found = new List<Building>();

        internal static void Step(Map map, CleanLedger ledger, ref int last, int now)
        {
            if (!Enabled)
            {
                last = -1;
                return;
            }
            if (!UseRule.Due(now, last)) return;
            int used = UseRule.Counted(now, last);
            last = now;
            if (used <= 0) return;
            Meter.Begin(Meter.Use);
            try
            {
                found.Clear();
                UseFacts.InUse(map, found);
                Looks++;
                if (found.Count == 0) return;
                MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
                MapFacts facts = driver != null ? driver.Now().facts : null;
                if (facts == null) return;
                for (int i = 0; i < found.Count; i++)
                {
                    Building bench = found[i];
                    int from = facts.SpawnTick(bench);
                    if (facts.PlacedWithMap(bench, from)) continue;
                    int to = UseRule.Advance(from, now, used);
                    if (to <= from || to < 0) continue;
                    ledger.Set(bench.thingIDNumber, to);
                    Moved++;
                }
            }
            finally
            {
                found.Clear();
                Meter.End(Meter.Use);
            }
        }
    }
}
