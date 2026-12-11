using System;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Host
{
    internal static class SettingsWindow
    {
        private const float Widest = 820f, RowHeight = 30f, TitleHeight = 32f, Pad = 10f;
        private const float LabelWidth = 300f, ValueWidth = 170f;
        private const int Groups = 10;

        private static readonly string[] KindKeys = { null, "WX_KindWood", "WX_KindStone", "WX_KindRustingMetal", "WX_KindMetal", "WX_KindFabric", "WX_KindLeather" };
        private static readonly string[] PlaceKeys = { "WX_PlaceOutdoor", "WX_PlaceIndoor", "WX_PlaceSpace", "WX_PlaceUnderground", "WX_PlacePlayer" };
        private static readonly string[] AutoKeys = { "WX_AutoOff", "WX_AutoHome", "WX_AutoZone" };
        private static readonly string[] DustStyleKeys = { "WX_DustStyleSoft", "WX_DustStyleGrainy" };

        private static Vector2 scroll;
        private static float viewHeight = 900f;
        private static readonly float[] heights = new float[Groups];

        internal static float ScrollY
        {
            get { return scroll.y; }
            set { scroll.y = Mathf.Max(0f, value); }
        }

        internal static float ViewHeight
        {
            get { return viewHeight; }
        }

        internal static void Draw(Rect inRect, WeatheringSettings s)
        {
            var view = new Rect(0f, 0f, inRect.width - 18f, viewHeight);
            Widgets.BeginScrollView(inRect, ref scroll, view, true);
            var list = new Listing_Standard { maxOneColumn = true };
            list.Begin(new Rect(0f, 0f, Mathf.Min(view.width, Widest), 100000f));

            Listing_Standard box = Begin(list, 0, "WX_SectionGeneral");
            Check(box, "WX_Enabled", ref s.enabled);
            s.cap = Slider(box, "WX_Cap", s.cap, 0f, 1f, 0.05f, Percent(s.cap));
            s.daysToFull = Slider(box, "WX_DaysToFull", s.daysToFull, 30f, 600f, 15f, "WX_DaysYears".Translate(s.daysToFull.ToString("0"), (s.daysToFull / 60f).ToString("0.#")));
            int[] choices = Schedule.DayChoices;
            int index = Math.Max(0, Array.IndexOf(choices, s.updateDays));
            float picked = Slider(box, "WX_UpdateDays", index, 0f, choices.Length - 1, 1f, "WX_Days".Translate(choices[index].ToString()));
            s.updateDays = choices[Mathf.Clamp(Mathf.RoundToInt(picked), 0, choices.Length - 1)];
            s.hideFarZoom = Slider(box, "WX_HideFar", s.hideFarZoom, WeatheringSettings.HideFarLeast, WeatheringSettings.HideFarNever, 3f,
                s.hideFarZoom >= WeatheringSettings.HideFarNever ? "WX_HideFarNever".Translate() : "WX_HideFarFrom".Translate(s.hideFarZoom.ToString("0")));
            Places(box, s);
            Check(box, "WX_FreshStart", ref s.freshStart);
            End(list, box, 0);

            box = Begin(list, 1, "WX_SectionMarks");
            float markCell = MarkHead(box);
            s.mossStrength = Mark(box, markCell, "WX_Moss", ref s.moss, s.mossStrength, s, 0);
            s.ivyStrength = Mark(box, markCell, "WX_Ivy", ref s.ivy, s.ivyStrength, s, 5);
            s.stainStrength = Mark(box, markCell, "WX_Stain", ref s.stain, s.stainStrength, s, 1);
            s.rustStrength = Mark(box, markCell, "WX_Rust", ref s.rust, s.rustStrength, s, 2);
            s.sootStrength = Mark(box, markCell, "WX_Soot", ref s.soot, s.sootStrength, s, 3);
            s.dustStrength = Mark(box, markCell, "WX_Dust", ref s.dust, s.dustStrength, s, 4);
            s.dustStyle = Choice(box, "WX_DustStyle", s.dustStyle, DustStyleKeys);
            End(list, box, 1);

            box = Begin(list, 2, "WX_SectionMaterials");
            Materials(box, s);
            End(list, box, 2);

            box = Begin(list, 3, "WX_SectionFactions");
            s.settlementDaysMin = Slider(box, "WX_SettlementMin", s.settlementDaysMin, 0f, 240f, 5f, "WX_Days".Translate(s.settlementDaysMin.ToString("0")));
            float oldest = Slider(box, "WX_SettlementMax", s.settlementDaysMax, 0f, 240f, 5f, "WX_Days".Translate(s.settlementDaysMax.ToString("0")));
            s.settlementDaysMax = Mathf.Max(s.settlementDaysMin, oldest);
            End(list, box, 3);

            box = Begin(list, 4, "WX_SectionOrders");
            Check(box, "WX_RestoreOrder", ref s.restoreOrder);
            Check(box, "WX_RestoreGizmo", ref s.restoreGizmo);
            s.autoRestore = Choice(box, "WX_AutoRestore", s.autoRestore, AutoKeys);
            s.autoThreshold = Slider(box, "WX_AutoThreshold", Mathf.Clamp(s.autoThreshold, AutoRule.Least, AutoRule.Most), AutoRule.Least, AutoRule.Most, 0.05f, Percent(s.autoThreshold));
            End(list, box, 4);

            box = Begin(list, 5, "WX_SectionEffects");
            box.Label("WX_EffectsNote".Translate(), -1f, (string)null);
            box.Gap(4f);
            Check(box, "WX_EffectBench", ref s.effectBench);
            s.effectBenchStrength = Slider(box, "WX_EffectStrength", s.effectBenchStrength, 0f, 2f, 0.1f, Percent(s.effectBenchStrength));
            Check(box, "WX_EffectBeauty", ref s.effectBeauty);
            s.effectBeautyStrength = Slider(box, "WX_EffectStrength", s.effectBeautyStrength, 0f, 2f, 0.1f, Percent(s.effectBeautyStrength));
            Check(box, "WX_EffectClean", ref s.effectClean);
            s.effectCleanStrength = Slider(box, "WX_EffectStrength", s.effectCleanStrength, 0f, 2f, 0.1f, Percent(s.effectCleanStrength));
            End(list, box, 5);

            box = Begin(list, 6, "WX_SectionEffectDoor");
            GUI.color = new Color(1f, 0.82f, 0.35f);
            box.Label("WX_EffectDoorWarning".Translate(), -1f, (string)null);
            GUI.color = Color.white;
            box.Gap(4f);
            Check(box, "WX_EffectDoor", ref s.effectDoor);
            s.effectDoorStrength = Slider(box, "WX_EffectStrength", s.effectDoorStrength, 0f, 2f, 0.1f, Percent(s.effectDoorStrength));
            End(list, box, 6);

            box = Begin(list, 7, "WX_SectionExclude");
            box.Label("WX_ExcludeNote".Translate(), -1f, (string)null);
            box.Gap(4f);
            Rect open = box.GetRect(RowHeight);
            TooltipHandler.TipRegion(open, "WX_ExcludeOpenTip".Translate());
            if (Widgets.ButtonText(new Rect(open.x, open.y, 260f, RowHeight - 2f), "WX_ExcludeOpen".Translate()))
            {
                Find.WindowStack.TryRemove(typeof(ExcludeWindow), false);
                Find.WindowStack.Add(new ExcludeWindow(s));
            }
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(open.x + 272f, open.y, open.width - 272f, open.height), "WX_ExcludeCount".Translate(((s.excluded != null ? s.excluded.Count : 0) + ApiBridge.LeftOutByDefaultCount).ToString()));
            Text.Anchor = TextAnchor.UpperLeft;
            End(list, box, 7);

            box = Begin(list, 9, "WX_SectionExperimental");
            box.Label("WX_ExperimentalNote".Translate(), -1f, (string)null);
            box.Gap(4f);
            Check(box, "WX_LooseChunks", ref s.looseChunks);
            Check(box, "WX_LooseBones", ref s.looseBones);
            End(list, box, 9);

            box = Begin(list, 8, "WX_SectionMods");
            Check(box, "WX_RimTalk", ref s.rimTalkContext);
            End(list, box, 8);

            Rect foot = list.GetRect(RowHeight + 4f);
            if (Widgets.ButtonText(new Rect(foot.x, foot.y, 220f, RowHeight), "WX_Reset".Translate())) s.Reset();
            viewHeight = list.CurHeight + 12f;
            list.End();
            Widgets.EndScrollView();
        }

        private static Listing_Standard Begin(Listing_Standard outer, int group, string titleKey)
        {
            Rect title = outer.GetRect(TitleHeight);
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.LowerLeft;
            Widgets.Label(title, titleKey.Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            Rect frame = outer.GetRect(heights[group] > 0f ? heights[group] : 120f);
            Widgets.DrawMenuSection(frame);
            var inner = new Listing_Standard { maxOneColumn = true };
            inner.Begin(frame.ContractedBy(Pad));
            return inner;
        }

        private static void End(Listing_Standard outer, Listing_Standard inner, int group)
        {
            heights[group] = inner.CurHeight + 2f * Pad;
            inner.End();
            outer.Gap(8f);
        }

        private static string Percent(float value)
        {
            return Mathf.RoundToInt(value * 100f) + "%";
        }

        private static void Check(Listing_Standard list, string key, ref bool value)
        {
            Rect row = list.GetRect(RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            TooltipHandler.TipRegion(row, (key + "Tip").Translate());
            Widgets.CheckboxLabeled(new Rect(row.x, row.y, LabelWidth - 40f, row.height), key.Translate(), ref value, false, null, null, false, false);
        }

        private static float Slider(Listing_Standard list, string key, float value, float min, float max, float step, string shown)
        {
            Rect row = list.GetRect(RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            TooltipHandler.TipRegion(row, (key + "Tip").Translate());
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x, row.y, LabelWidth, row.height), key.Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            return Bar(new Rect(row.x + LabelWidth, row.y, row.width - LabelWidth, row.height), value, min, max, step, shown);
        }

        private static void Places(Listing_Standard list, WeatheringSettings s)
        {
            Rect row = list.GetRect(RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            var name = new Rect(row.x, row.y, LabelWidth, row.height);
            TooltipHandler.TipRegion(name, "WX_PlacesTip".Translate());
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(name, "WX_Places".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            float room = row.width - LabelWidth, spare = room;
            for (int i = 0; i < PlaceKeys.Length; i++) spare -= PlaceWidth(i);
            float even = spare < 0f ? room / PlaceKeys.Length : -1f;
            float gap = spare < 0f ? 0f : spare / PlaceKeys.Length;
            float x = row.x + LabelWidth;
            x = Place(row, 0, x, even, gap, ref s.placeOutdoor);
            x = Place(row, 1, x, even, gap, ref s.placeIndoor);
            x = Place(row, 2, x, even, gap, ref s.placeSpace);
            x = Place(row, 3, x, even, gap, ref s.placeUnderground);
            Place(row, 4, x, even, gap, ref s.playerOwned);
        }

        private static float PlaceWidth(int column)
        {
            return Text.CalcSize(PlaceKeys[column].Translate()).x + 10f + 24f;
        }

        private static float Place(Rect row, int column, float x, float even, float gap, ref bool value)
        {
            var at = new Rect(x, row.y, even >= 0f ? even - 14f : PlaceWidth(column), row.height);
            TooltipHandler.TipRegion(at, (PlaceKeys[column] + "Tip").Translate());
            Widgets.CheckboxLabeled(at, PlaceKeys[column].Translate(), ref value, false, null, null, false, false);
            return even >= 0f ? x + even : at.xMax + gap;
        }

        private static int Choice(Listing_Standard list, string key, int value, string[] keys)
        {
            Rect row = list.GetRect(RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            var name = new Rect(row.x, row.y, LabelWidth, row.height);
            TooltipHandler.TipRegion(name, (key + "Tip").Translate());
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(name, key.Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            float cell = (row.width - LabelWidth) / keys.Length;
            if (value < 0 || value >= keys.Length) value = 0;
            for (int i = 0; i < keys.Length; i++)
            {
                var at = new Rect(row.x + LabelWidth + i * cell, row.y + (row.height - 24f) / 2f, cell - 14f, 24f);
                TooltipHandler.TipRegion(at, (keys[i] + "Tip").Translate());
                Text.Anchor = TextAnchor.MiddleRight;
                Widgets.Label(new Rect(at.x, at.y, at.width - 24f - 6f, at.height), keys[i].Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                if (Widgets.RadioButtonLabeled(at, "", value == i, false)) value = i;
            }
            return value;
        }

        private const float MarkNameWidth = 190f;

        private static float MarkHead(Listing_Standard list)
        {
            Rect head = list.GetRect(RowHeight - 4f);
            float cell = (head.width - MarkNameWidth) / 3f;
            string[] columns = { "WX_ColumnAmount", "WX_ColumnDensity", "WX_ColumnVivid" };
            for (int c = 0; c < 3; c++)
            {
                var at = new Rect(head.x + MarkNameWidth + c * cell, head.y, cell, head.height);
                TooltipHandler.TipRegion(at, (columns[c] + "Tip").Translate());
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(1f, 1f, 1f, 0.7f);
                Widgets.Label(at, columns[c].Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
            }
            Widgets.DrawLineHorizontal(head.x, head.yMax, head.width);
            return cell;
        }

        private static float Mark(Listing_Standard list, float cell, string key, ref bool on, float strength, WeatheringSettings s, int mark)
        {
            Rect row = list.GetRect(RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            var name = new Rect(row.x, row.y, MarkNameWidth - 30f, row.height);
            TooltipHandler.TipRegion(name, (key + "Tip").Translate());
            Widgets.CheckboxLabeled(name, key.Translate(), ref on, false, null, null, false, false);
            var cells = new Rect(row.x + MarkNameWidth, row.y, row.width - MarkNameWidth, row.height);
            Color before = GUI.color;
            if (!on) GUI.color = new Color(1f, 1f, 1f, 0.35f);
            float picked = Cell(cells, 0, cell, strength, 2f);
            float density = Cell(cells, 1, cell, s.markDensity[mark], ColourRule.Most);
            float vivid = Cell(cells, 2, cell, s.markVivid[mark], ColourRule.Most);
            GUI.color = before;
            if (!on) return strength;
            s.markDensity[mark] = density;
            s.markVivid[mark] = vivid;
            return picked;
        }

        private static float Bar(Rect area, float value, float min, float max, float step, string shown)
        {
            float valueWidth = Mathf.Min(ValueWidth, area.width * 0.4f);
            var slider = new Rect(area.x, area.y + (area.height - 18f) / 2f, area.width - valueWidth - 8f, 18f);
            float picked = Widgets.HorizontalSlider(slider, value, min, max, true, null, null, null, step);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(area.xMax - valueWidth, area.y, valueWidth, area.height), shown);
            Text.Anchor = TextAnchor.UpperLeft;
            return picked;
        }

        private static void Materials(Listing_Standard list, WeatheringSettings s)
        {
            list.Label("WX_MaterialsNote".Translate(), -1f, (string)null);
            list.Gap(4f);
            const float kindWidth = 150f;
            Rect head = list.GetRect(RowHeight - 4f);
            float cell = (head.width - kindWidth) / 4f;
            string[] columns = { "WX_Moss", "WX_Stain", "WX_Rust", "WX_Dust" };
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            for (int c = 0; c < 4; c++) Widgets.Label(new Rect(head.x + kindWidth + c * cell, head.y, cell, head.height), columns[c].Translate());
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.DrawLineHorizontal(head.x, head.yMax, head.width);

            for (int kind = 1; kind < MaterialRule.Kinds; kind++)
            {
                Rect row = list.GetRect(RowHeight);
                Widgets.DrawHighlightIfMouseover(row);
                var name = new Rect(row.x, row.y, kindWidth, row.height);
                TooltipHandler.TipRegion(name, (KindKeys[kind] + "Tip").Translate());
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(name, KindKeys[kind].Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                var cells = new Rect(row.x + kindWidth, row.y, row.width - kindWidth, row.height);
                TooltipHandler.TipRegion(cells, "WX_MaterialsNoteTip".Translate());
                s.materialMoss[kind] = Cell(cells, 0, cell, s.materialMoss[kind]);
                s.materialGrime[kind] = Cell(cells, 1, cell, s.materialGrime[kind]);
                if (kind == (int)MaterialKind.RustingMetal)
                {
                    s.materialRust = Cell(cells, 2, cell, s.materialRust);
                }
                else
                {
                    Text.Anchor = TextAnchor.MiddleCenter;
                    GUI.color = new Color(1f, 1f, 1f, 0.3f);
                    Widgets.Label(new Rect(cells.x + 2f * cell, cells.y, cell, cells.height), "-");
                    GUI.color = Color.white;
                    Text.Anchor = TextAnchor.UpperLeft;
                }
                s.materialDust[kind] = Cell(cells, 3, cell, s.materialDust[kind]);
            }
            list.Gap(6f);
            Rect foot = list.GetRect(RowHeight);
            if (Widgets.ButtonText(new Rect(foot.x, foot.y, 260f, RowHeight - 2f), "WX_MaterialsReset".Translate())) s.ResetMaterials();
        }

        private static float Cell(Rect cells, int column, float width, float value, float most = MaterialRule.Most)
        {
            var area = new Rect(cells.x + column * width + 8f, cells.y, width - 12f, cells.height);
            var slider = new Rect(area.x, area.y + (area.height - 18f) / 2f, area.width - 50f, 18f);
            float picked = Widgets.HorizontalSlider(slider, value, 0f, most, true, null, null, null, 0.05f);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(area.xMax - 48f, area.y, 48f, area.height), Percent(picked));
            Text.Anchor = TextAnchor.UpperLeft;
            return Mathf.Round(picked * 20f) / 20f;
        }
    }
}
