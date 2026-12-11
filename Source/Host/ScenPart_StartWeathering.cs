using RimWorld;
using UnityEngine;
using Verse;

namespace Weathering.Host
{
    internal sealed class ScenPart_StartWeathering : ScenPart
    {
        internal const float Step = 0.05f;

        internal float degree;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref degree, "degree", 0f);
        }

        public override void DoEditInterface(Listing_ScenEdit listing)
        {
            Rect row = listing.GetScenPartRect(this, RowHeight);
            TooltipHandler.TipRegion(row, "WX_ScenStartWeatheringTip".Translate());
            const float shown = 56f;
            var slider = new Rect(row.x, row.y + (row.height - 18f) / 2f, row.width - shown - 8f, 18f);
            degree = Widgets.HorizontalSlider(slider, Mathf.Clamp01(degree), 0f, 1f, true, null, null, null, Step);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(row.xMax - shown, row.y, shown, row.height), Shown());
            Text.Anchor = TextAnchor.UpperLeft;
        }

        public override string Summary(Scenario scen)
        {
            return "WX_ScenStartWeathering".Translate(Shown());
        }

        public override void Randomize()
        {
            degree = Rand.RangeInclusive(0, Mathf.RoundToInt(1f / Step)) * Step;
        }

        public override int GetHashCode()
        {
            return base.GetHashCode() ^ Mathf.RoundToInt(degree * 1000f);
        }

        private string Shown()
        {
            return Mathf.RoundToInt(Mathf.Clamp01(degree) * 100f) + "%";
        }

        internal static float OfGame()
        {
            Game game = Current.Game;
            Scenario scenario = game != null ? game.Scenario : null;
            if (scenario == null) return -1f;
            foreach (ScenPart part in scenario.AllParts)
            {
                var mine = part as ScenPart_StartWeathering;
                if (mine != null) return Mathf.Clamp01(mine.degree);
            }
            return -1f;
        }
    }
}
