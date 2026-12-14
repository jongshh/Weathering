using System;
using System.Diagnostics;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Sources;

namespace Weathering.Render
{
    internal static class MapPreparation
    {
        private const string TextKey = "WX_Preparing";

        internal static bool Off;
        internal static double StepMs = PrepRule.StepMs;
        internal static double MostSeconds = PrepRule.MostSeconds;
        internal static bool ThrowOnce;
        internal static Action StepSink;

        internal static int Prepared, LastSteps, LastAsked, LastThings, LastWorkers, LastLeft;
        internal static double LastMs, LastAskMs, LastBakeMs, LastLongestMs;
        internal static string LastEnd = "none";

        internal static void Ask(MapDrawLayer_WeatheringDriver driver)
        {
            if (Off || driver == null || !Tuning.Current.enabled) return;
            var job = new Job(driver);
            LongEventHandler.QueueLongEvent(job.Begin, TextKey, false, job.Failed);
        }

        private sealed class Job
        {
            private readonly MapDrawLayer_WeatheringDriver driver;
            private readonly Map map;
            private readonly Stopwatch clock = new Stopwatch();
            private int total;
            private int steps;
            private int workers;
            private double longest;

            internal Job(MapDrawLayer_WeatheringDriver driver)
            {
                this.driver = driver;
                map = driver.OwnMap;
            }

            internal void Begin()
            {
                clock.Start();
                Prepared++;
                LastEnd = "working";
                LastSteps = 0;
                LastLongestMs = 0;
                LastBakeMs = 0;
                try
                {
                    if (Gone()) return;
                    workers = PrepRule.Workers(SystemInfo.processorCount, SystemInfo.systemMemorySize);
                    LastWorkers = workers;
                    int askedBefore = MapCache.Asked;
                    driver.BakeEverySection();
                    LastThings = driver.Realtime.AskAll(map);
                    LastAsked = MapCache.Asked - askedBefore;
                    LastAskMs = clock.Elapsed.TotalMilliseconds;
                    total = MapCache.Left;
                    Meter.Restart();
                    if (total == 0 && !LinkTiles.Pending)
                    {
                        driver.BakedEverySection();
                        End("done", false);
                        return;
                    }
                    Next();
                }
                catch (Exception e)
                {
                    Failed(e);
                }
            }

            private void Step()
            {
                try
                {
                    if (Gone()) return;
                    if (ThrowOnce && steps > 0)
                    {
                        ThrowOnce = false;
                        throw new InvalidOperationException("WX isolation test: thrown on purpose by the development build.");
                    }
                    steps++;
                    LastSteps = steps;
                    double began = clock.Elapsed.TotalMilliseconds;
                    bool more = MapCache.Drain(StepMs, workers);
                    longest = Math.Max(longest, clock.Elapsed.TotalMilliseconds - began);
                    LastLongestMs = longest;
                    Action sink = StepSink;
                    if (sink != null) sink();
                    Meter.Restart();
                    int left = MapCache.Left;
                    LongEventHandler.SetCurrentEventText(TextKey.Translate() + " (" + Math.Max(0, total - left) + "/" + Math.Max(total, left) + ")");
                    if (!more)
                    {
                        End("done", true);
                        return;
                    }
                    if (clock.Elapsed.TotalSeconds >= MostSeconds)
                    {
                        End("time", true);
                        return;
                    }
                    Next();
                }
                catch (Exception e)
                {
                    Failed(e);
                }
            }

            private void Next()
            {
                LongEventHandler.QueueLongEvent(Step, TextKey, false, Failed);
            }

            private bool Gone()
            {
                if (map != null && Find.Maps != null && Find.Maps.Contains(map) && MapDrawLayer_WeatheringDriver.For(map) == driver) return false;
                End("gone", false);
                return true;
            }

            private void End(string how, bool bake)
            {
                LastEnd = how;
                try
                {
                    if (bake)
                    {
                        double began = clock.Elapsed.TotalMilliseconds;
                        driver.BakeEverySection();
                        driver.BakedEverySection();
                        LastBakeMs = clock.Elapsed.TotalMilliseconds - began;
                    }
                }
                finally
                {
                    MapCache.EndDrain();
                    Meter.Restart();
                    LastLeft = MapCache.Left;
                    LastMs = clock.Elapsed.TotalMilliseconds;
                }
            }

            internal void Failed(Exception e)
            {
                LastEnd = "failed";
                try
                {
                    MapCache.EndDrain();
                }
                finally
                {
                    LastLeft = MapCache.Left;
                    LastMs = clock.Elapsed.TotalMilliseconds;
                    Log.Error("[Weathering] Preparing the weathering of a map while it loads failed. What is left of it comes during play: " + e);
                }
            }
        }
    }
}
