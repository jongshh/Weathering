using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Host
{
    internal sealed class NoticeWindow : Window
    {
        internal static readonly string[] FloorKeys = { "WX_FloorsFull", "WX_FloorsSeams", "WX_FloorsOff" };

        private readonly WeatheringMod mod;
        private readonly WeatheringSettings settings;
        private float height;

        internal NoticeWindow(WeatheringMod mod, WeatheringSettings settings)
        {
            this.mod = mod;
            this.settings = settings;
            forcePause = true;
            doCloseX = true;
            draggable = true;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = false;
        }

        public override Vector2 InitialSize
        {
            get { return new Vector2(800f, 340f); }
        }

        internal float Height
        {
            get { return height; }
        }

        public override void DoWindowContents(Rect inRect)
        {
            string before = settings.Signature();
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 30f, 34f), "WX_NoticeTitle".Translate());
            Text.Font = GameFont.Small;
            var list = new Listing_Standard { maxOneColumn = true };
            list.Begin(new Rect(inRect.x, inRect.y + 42f, inRect.width, inRect.height - 42f - 44f));
            list.Label("WX_NoticeText".Translate(), -1f, (string)null);
            list.GapLine(12f);
            SettingsWindow.Presets(list, settings);
            settings.Floors = SettingsWindow.Choice(list, "WX_NoticeFloors", settings.Floors, FloorKeys);
            SettingsWindow.Check(list, "WX_Ivy", ref settings.ivy);
            settings.markStyle = SettingsWindow.Choice(list, "WX_MarkStyle", settings.markStyle, SettingsWindow.MarkStyleKeys);
            height = 42f + list.CurHeight + 44f;
            list.End();

            var button = new Rect(inRect.x, inRect.yMax - 36f, 240f, 34f);
            if (Widgets.ButtonText(button, "WX_NoticeAll".Translate()))
            {
                Close();
                Find.WindowStack.Add(new RimWorld.Dialog_Options(mod));
            }
            button.x = inRect.xMax - 160f;
            button.width = 160f;
            if (Widgets.ButtonText(button, "WX_NoticeClose".Translate())) Close();
            mod.Apply(before);
        }

        public override void PreClose()
        {
            base.PreClose();
            Notices.Seen();
        }
    }
}
