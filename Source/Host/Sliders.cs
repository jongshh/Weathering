using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using Weathering.Core;

namespace Weathering.Host
{
    internal static class Sliders
    {
        private const float SoundEvery = 0.075f;
        private static readonly Color RailColour = new Color(0.6f, 0.6f, 0.6f);

        private static Texture2D rail, handle;
        private static int held;
        private static float soundAt = -1f;

        internal static int PressNumber;
        internal static float PressShare;

        internal static int Held
        {
            get { return held; }
        }

        internal static float Draw(Rect rect, int number, float value, float min, float max, float step, bool active = true)
        {
            if ((object)rail == null)
            {
                rail = ContentFinder<Texture2D>.Get("UI/Buttons/SliderRail", true);
                handle = ContentFinder<Texture2D>.Get("UI/Buttons/SliderHandle", true);
            }
            Event now = Event.current;
            if (held == number && (now.rawType == EventType.MouseUp || (now.type == EventType.Repaint && !Input.GetMouseButton(0)))) held = 0;

            var line = new Rect(rect.x + 6f, rect.y + Mathf.Round((rect.height - 10f) / 2f) + 2f, rect.width - 12f, 8f);
            Color before = GUI.color;
            GUI.color = RailColour * before;
            Widgets.DrawAtlas(line, rail);
            GUI.color = before;
            float x = line.x - 6f + line.width * SliderRule.Share(value, min, max);
            GUI.DrawTexture(new Rect(x, line.center.y - 6f, 12f, 12f), handle);
            bool pressed = PressNumber == number && now.type == EventType.Repaint;
            if (pressed) PressNumber = 0;
            if (!active) return value;

            float picked = value;
            if (pressed)
            {
                held = number;
                picked = SliderRule.At(line.x + line.width * PressShare, line.x, line.width, min, max);
            }
            else if (now.type == EventType.MouseDown && now.button == 0 && Mouse.IsOver(rect))
            {
                held = number;
                picked = SliderRule.At(now.mousePosition.x, line.x, line.width, min, max);
                Sound(true);
                now.Use();
            }
            else if (held == number && UnityGUIBugsFixer.MouseDrag(0))
            {
                picked = SliderRule.At(now.mousePosition.x, line.x, line.width, min, max);
                if (now.type == EventType.MouseDrag) now.Use();
            }
            picked = SliderRule.Snap(picked, step);
            if (picked != value) Sound(false);
            return picked;
        }

        private static void Sound(bool taken)
        {
            float time = Time.realtimeSinceStartup;
            if (!taken && time <= soundAt + SoundEvery) return;
            soundAt = time;
            SoundDefOf.DragSlider.PlayOneShotOnCamera(null);
        }
    }
}
