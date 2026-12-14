using System.Collections.Generic;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Render
{
    internal sealed class RealtimeOverlay
    {
        private readonly RealtimeSurvey survey = new RealtimeSurvey();
        private readonly RealtimeStill still = new RealtimeStill();
        private readonly List<RealtimeItem> items = new List<RealtimeItem>();
        private bool modeChangedBefore;
        private ulong lastShows;
        private const double BusyFrameMs = 0.4;

        internal int quads;
        internal int moved;

        internal int doors { get { return survey.doors; } }
        internal int things { get { return survey.things; } }
        internal int panelPairs { get { return survey.panelPairs; } }
        internal int pictures { get { return survey.pictures; } }
        internal int tops { get { return survey.tops; } }
        internal int spinners { get { return survey.spinners; } }
        internal int rebuilds { get { return still.rebuilds; } }
        internal int CandidateCount { get { return survey.CandidateCount; } }

        internal void Forget(int id)
        {
            survey.Forget(id);
        }

        internal void Changed()
        {
            survey.Changed();
        }

        internal void SearchAgain()
        {
            survey.SearchAgain();
        }

        internal int AskAll(Map map)
        {
            return survey.AskAll(map);
        }

        internal void WeighAgain()
        {
            survey.WeighAgain();
        }

        internal void Draw(MapDrawLayer_WeatheringDriver driver, Map map)
        {
            survey.ResetCounts();
            quads = 0;
            moved = 0;
            if (!Tuning.Current.enabled) return;

            int frame = Time.frameCount;
            survey.Search(map, frame);

            Meter.Begin(Meter.Collect);
            ulong shows;
            try
            {
                survey.Collect(map, driver, driver.Now(), items, frame);
                shows = survey.Unchanged ? lastShows : RealtimeStill.Signature(items);
                lastShows = shows;
            }
            finally
            {
                Meter.End(Meter.Collect);
            }
            if (items.Count == 0)
            {
                still.Forget();
                return;
            }

            bool modeWas = survey.ModeChanged || modeChangedBefore;
            modeChangedBefore = survey.ModeChanged;
            bool atOnce = survey.Transitions > 0 || modeWas;
            bool due = still.Changed(shows, frame, survey.Waiting > 0 && !atOnce);
            bool keptFree = Meter.TakeReservation(Meter.ForStill);
            if (due && !atOnce && !keptFree && still.Built && MapDrawLayer_WeatheringDriver.Budgeted && Meter.FrameMs >= BusyFrameMs)
            {
                Meter.Reserve(Meter.ForStill);
                due = false;
            }
            if (due)
            {
                Meter.Begin(Meter.Rebuild);
                try
                {
                    still.Rebuild(items, driver, map, shows, frame, survey);
                }
                finally
                {
                    Meter.End(Meter.Rebuild);
                }
            }

            Meter.Begin(Meter.Draw);
            try
            {
                quads = still.Draw();
                moved = RealtimeParts.Draw(items, frame, survey, ref quads);
            }
            finally
            {
                Meter.End(Meter.Draw);
            }
        }
    }
}
