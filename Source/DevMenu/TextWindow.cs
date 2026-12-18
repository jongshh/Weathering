using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Weathering.DevMenu
{
    internal sealed class TextWindow : Window
    {
        private const float TopHeight = 36f;
        private readonly string title;
        private readonly string text;
        private readonly List<string> lines;
        private Vector2 scroll;

        internal TextWindow(string title, string text)
        {
            this.title = title;
            this.text = text ?? "";
            lines = new List<string>(this.text.Split('\n'));
            doCloseX = true;
            doCloseButton = false;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;
            draggable = true;
            resizeable = true;
        }

        public override Vector2 InitialSize { get { return new Vector2(720f, 600f); } }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 140f, TopHeight), title);
            Text.Font = GameFont.Small;
            if (Widgets.ButtonText(new Rect(inRect.xMax - 130f, inRect.y, 100f, 28f), "Copy")) GUIUtility.systemCopyBuffer = text;

            Rect outRect = new Rect(inRect.x, inRect.y + TopHeight + 4f, inRect.width, inRect.height - TopHeight - 4f);
            float line = Text.LineHeight;
            Rect view = new Rect(0f, 0f, outRect.width - 16f, line * lines.Count);
            Widgets.BeginScrollView(outRect, ref scroll, view);
            bool wrap = Text.WordWrap;
            Text.WordWrap = false;
            int first = Mathf.Max(0, (int)(scroll.y / line));
            int last = Mathf.Min(lines.Count - 1, first + (int)(outRect.height / line) + 1);
            for (int i = first; i <= last; i++) Widgets.Label(new Rect(0f, i * line, view.width, line), lines[i]);
            Text.WordWrap = wrap;
            Widgets.EndScrollView();
        }
    }
}
