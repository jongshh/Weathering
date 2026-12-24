using System;
using RimWorld;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Host
{
    internal static class SettingsWindow
    {
        private const float Widest = 820f, RowHeight = 30f, TitleHeight = 32f, Pad = 10f;
        private const float LabelWidth = 300f, ValueWidth = 170f;
        private const int Groups = 18;
        private const float TabHeight = 32f;
        internal const int TabGeneral = 0, TabWeathering = 1, TabRestore = 2, TabEffects = 3, TabAdvanced = 4, Tabs = 5;
        private static readonly string[] TabKeys = { "WX_TabGeneral", "WX_TabWeathering", "WX_TabRestore", "WX_TabEffects", "WX_TabAdvanced" };
        private static readonly string[] KindKeys = { null, "WX_KindWood", "WX_KindStone", "WX_KindRustingMetal", "WX_KindMetal", "WX_KindFabric", "WX_KindLeather" };
        private static readonly string[] PlaceKeys = { "WX_PlaceOutdoor", "WX_PlaceIndoor", "WX_PlaceSpace", "WX_PlaceUnderground", "WX_PlacePlayer" };
        private static readonly string[] AutoKeys = { "WX_AutoOff", "WX_AutoHome", "WX_AutoZone" };
        private static readonly string[] DustStyleKeys = { "WX_DustStyleSoft", "WX_DustStyleGrainy" };
        internal static readonly string[] MarkStyleKeys = { "WX_MarkStyleA", "WX_MarkStyleB" };

        private static int tab;
        private static readonly Vector2[] scrolls = new Vector2[Tabs];
        private static readonly float[] viewHeights = new float[Tabs];
        private static System.Collections.Generic.List<TabRecord> tabRecords;
        private static long diskBytes = -1;
        private static float diskCountedAt = -100f;
        private static readonly float[] heights = new float[Groups];
        private static int sliders;
        private static int lines;
        private const float ChildIndent = 24f;

        internal static int SliderCount
        {
            get { return sliders; }
        }

        internal static int LineCount
        {
            get { return lines; }
        }

        internal static float ScrollY
        {
            get { return scrolls[tab].y; }
            set { scrolls[tab].y = Mathf.Max(0f, value); }
        }

        internal static float ViewHeight
        {
            get { return viewHeights[tab] > 0f ? viewHeights[tab] : 900f; }
        }

        private static float shownHeight;
        internal static float ShownHeight
        {
            get { return shownHeight; }
        }

        internal static int Tab
        {
            get { return tab; }
            set { tab = Mathf.Clamp(value, 0, Tabs - 1); }
        }

        internal static void Draw(Rect inRect, WeatheringSettings s)
        {
            if (tabRecords == null)
            {
                tabRecords = new System.Collections.Generic.List<TabRecord>();
                for (int i = 0; i < Tabs; i++)
                {
                    int which = i;
                    tabRecords.Add(new TabRecord(TabKeys[i].Translate(), () => tab = which, () => tab == which));
                }
            }
            var body = new Rect(inRect.x, inRect.y + TabHeight, inRect.width, inRect.height - TabHeight);
            Widgets.DrawLineHorizontal(body.x, body.y, body.width);
            TabDrawer.DrawTabs(body, tabRecords, 200f);
            body.yMin += 8f;
            shownHeight = body.height;

            int shown = tab;
            var view = new Rect(0f, 0f, body.width - 18f, ViewHeight);
            sliders = 0;
            lines = 0;
            RestartCount = 0;
            Widgets.BeginScrollView(body, ref scrolls[shown], view, true);
            var list = new Listing_Standard { maxOneColumn = true };
            list.Begin(new Rect(0f, 0f, Mathf.Min(view.width, Widest), 100000f));
            switch (shown)
            {
                case TabGeneral: General(list, s); break;
                case TabWeathering: WeatheringTab(list, s); break;
                case TabRestore: Restore(list, s); break;
                case TabEffects: Effects(list, s); break;
                default: Advanced(list, s); break;
            }
            viewHeights[shown] = list.CurHeight + 12f;
            list.End();
            Widgets.EndScrollView();
        }

        private static readonly string[] PresetKeys = { "WX_PresetGentle", "WX_PresetPlain", "WX_PresetFast" };

        internal static void Presets(Listing_Standard list, WeatheringSettings s)
        {
            int at = s.Preset;
            int picked = Choice(list, at == PresetRule.Own ? "WX_PresetOwn" : "WX_Preset", at, PresetKeys, 0, true);
            if (picked != at) s.Preset = picked;
        }

        private static void General(Listing_Standard list, WeatheringSettings s)
        {
            Listing_Standard box = Begin(list, 17, "WX_SectionPreset");
            Presets(box, s);
            End(list, box, 17);

            box = Begin(list, 0, "WX_SectionGeneral");
            Check(box, "WX_Enabled", ref s.enabled);
            s.cap = Slider(box, "WX_Cap", s.cap, 0f, 1f, 0.05f, Percent(s.cap));
            s.daysToFull = Slider(box, "WX_DaysToFull", s.daysToFull, 30f, 600f, 15f, "WX_DaysYears".Translate(s.daysToFull.ToString("0"), (s.daysToFull / 60f).ToString("0.#")));
            int[] choices = Schedule.DayChoices;
            int index = Math.Max(0, SliderRule.Nearest(choices, s.updateDays));
            float picked = Slider(box, "WX_UpdateDays", index, 0f, choices.Length - 1, 1f, "WX_Days".Translate(s.updateDays.ToString()));
            int chosen = Mathf.Clamp(Mathf.RoundToInt(picked), 0, choices.Length - 1);
            if (chosen != index) s.updateDays = choices[chosen];
            End(list, box, 0);

            box = Begin(list, 1, "WX_SectionMarks");
            float markCell = MarkHead(box);
            s.mossStrength = Mark(box, markCell, "WX_Moss", ref s.moss, s.mossStrength, s, 0);
            s.ivyStrength = Mark(box, markCell, "WX_Ivy", ref s.ivy, s.ivyStrength, s, 5);
            s.stainStrength = Mark(box, markCell, "WX_Stain", ref s.stain, s.stainStrength, s, 1);
            s.rustStrength = Mark(box, markCell, "WX_Rust", ref s.rust, s.rustStrength, s, 2);
            s.sootStrength = Mark(box, markCell, "WX_Soot", ref s.soot, s.sootStrength, s, 3);
            s.dustStrength = Mark(box, markCell, "WX_Dust", ref s.dust, s.dustStrength, s, 4);
            End(list, box, 1);

            box = Begin(list, 10, "WX_SectionLook");
            if (s.dust) s.dustStyle = Choice(box, "WX_DustStyle", s.dustStyle, DustStyleKeys);
            if (s.stain || s.rust || s.soot) s.markStyle = Choice(box, "WX_MarkStyle", s.markStyle, MarkStyleKeys);
            Check(box, "WX_FloorOwned", ref s.floorOwned);
            Check(box, "WX_FloorOthers", ref s.floorOthers);
            if (s.floorOwned || s.floorOthers) s.floorAmount = Slider(box, "WX_FloorAmount", s.floorAmount, FloorRule.LeastPart, 1f, 0.05f, Percent(s.floorAmount), 1);
            s.hideFarZoom = Slider(box, "WX_HideFar", s.hideFarZoom, WeatheringSettings.HideFarLeast, WeatheringSettings.HideFarNever, 3f,
                s.hideFarZoom >= WeatheringSettings.HideFarNever ? "WX_HideFarNever".Translate() : "WX_HideFarFrom".Translate(s.hideFarZoom.ToString("0")));
            End(list, box, 10);

            Rect foot = list.GetRect(RowHeight + 4f);
            if (Widgets.ButtonText(new Rect(foot.x, foot.y, 220f, RowHeight), "WX_Reset".Translate())) s.Reset();
        }

        private static void WeatheringTab(Listing_Standard list, WeatheringSettings s)
        {
            Listing_Standard box = Begin(list, 11, "WX_SectionPlaces");
            Places(box, s);
            if (s.placeOutdoor) s.outdoorSpeed = Slider(box, "WX_OutdoorSpeed", s.outdoorSpeed, 0f, Tuning.SpeedMost, 0.05f, Percent(s.outdoorSpeed), 1);
            if (s.placeIndoor) s.indoorSpeed = Slider(box, "WX_IndoorSpeed", s.indoorSpeed, 0f, Tuning.SpeedMost, 0.05f, Percent(s.indoorSpeed), 1);
            Check(box, "WX_FreshStart", ref s.freshStart);
            End(list, box, 11);

            box = Begin(list, 2, "WX_SectionMaterials");
            Materials(box, s);
            End(list, box, 2);

            box = Begin(list, 3, "WX_SectionFactions");
            s.settlementDaysMin = Slider(box, "WX_SettlementMin", s.settlementDaysMin, 0f, 240f, 5f, "WX_Days".Translate(s.settlementDaysMin.ToString("0")));
            float oldest = Slider(box, "WX_SettlementMax", s.settlementDaysMax, 0f, 240f, 5f, "WX_Days".Translate(s.settlementDaysMax.ToString("0")));
            s.settlementDaysMax = Mathf.Max(s.settlementDaysMin, oldest);
            End(list, box, 3);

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
            Widgets.Label(new Rect(open.x + 272f, open.y, open.width - 272f, open.height), "WX_ExcludeCount".Translate(((s.excluded != null ? s.excluded.Count : 0) + (s.excludedFloors != null ? s.excludedFloors.Count : 0) + ApiBridge.LeftOutByDefaultCount + ApiBridge.FloorsLeftOutByDefaultCount).ToString()));
            Text.Anchor = TextAnchor.UpperLeft;
            End(list, box, 7);
        }

        private static void Restore(Listing_Standard list, WeatheringSettings s)
        {
            Listing_Standard box = Begin(list, 4, "WX_SectionOrders");
            Check(box, "WX_RestoreOrder", ref s.restoreOrder);
            if (s.restoreOrder)
            {
                Check(box, "WX_RestoreGizmo", ref s.restoreGizmo, 1);
                Check(box, "WX_KeepIvy", ref s.keepIvy, 1);
                s.autoRestore = Choice(box, "WX_AutoRestore", s.autoRestore, AutoKeys, 1);
                if (s.autoRestore != global::Weathering.Upkeep.AutoRestore.Off)
                {
                    s.autoThreshold = Slider(box, "WX_AutoThreshold", Mathf.Clamp(s.autoThreshold, AutoRule.Least, AutoRule.Most), AutoRule.Least, AutoRule.Most, 0.05f,
                        s.autoThreshold < 0.025f ? "WX_AutoThresholdVisible".Translate().ToString() : Percent(s.autoThreshold), 2);
                    Check(box, "WX_AutoMarks", ref s.autoMarks, 2);
                }
            }
            End(list, box, 4);
        }

        internal static int RestartCount;
        private static readonly Color Warning = new Color(1f, 0.82f, 0.35f);

        private static void Restart(Listing_Standard list, bool wanted, bool running)
        {
            if (wanted == running) return;
            RestartCount++;
            Rect row = list.GetRect(RowHeight - 4f);
            GUI.color = Warning;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x + ChildIndent, row.y, row.width - ChildIndent, row.height), "WX_RestartNeeded".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
        }

        private static void Effects(Listing_Standard list, WeatheringSettings s)
        {
            Listing_Standard box = Begin(list, 5, "WX_SectionEffects");
            box.Label("WX_EffectsNote".Translate(), -1f, (string)null);
            box.Gap(4f);
            Check(box, "WX_EffectBench", ref s.effectBench);
            Restart(box, s.effectBench, EffectTuning.bench);
            if (s.effectBench) s.effectBenchStrength = Slider(box, "WX_EffectStrength", s.effectBenchStrength, 0f, 2f, 0.1f, Percent(s.effectBenchStrength), 1);
            Check(box, "WX_EffectBeauty", ref s.effectBeauty);
            Restart(box, s.effectBeauty, EffectTuning.beauty);
            if (s.effectBeauty)
            {
                s.effectBeautyStrength = Slider(box, "WX_EffectStrength", s.effectBeautyStrength, 0f, 2f, 0.1f, Percent(s.effectBeautyStrength), 1);
                Check(box, "WX_EffectIvyBeauty", ref s.effectIvyBeauty, 1);
            }
            Check(box, "WX_EffectClean", ref s.effectClean);
            Restart(box, s.effectClean, EffectTuning.clean);
            if (s.effectClean) s.effectCleanStrength = Slider(box, "WX_EffectStrength", s.effectCleanStrength, 0f, 2f, 0.1f, Percent(s.effectCleanStrength), 1);
            if (s.effectBench || s.effectBeauty || s.effectClean || s.effectDoor)
                s.effectStart = Slider(box, "WX_EffectStart", Mathf.Clamp(s.effectStart, 0f, EffectRule.MostStart), 0f, EffectRule.MostStart, 0.05f, Percent(s.effectStart));
            End(list, box, 5);

            box = Begin(list, 6, "WX_SectionEffectDoor");
            GUI.color = Warning;
            box.Label("WX_EffectDoorWarning".Translate(), -1f, (string)null);
            GUI.color = Color.white;
            box.Gap(4f);
            Check(box, "WX_EffectDoor", ref s.effectDoor);
            Restart(box, s.effectDoor, EffectTuning.door);
            if (s.effectDoor) s.effectDoorStrength = Slider(box, "WX_EffectStrength", s.effectDoorStrength, 0f, 2f, 0.1f, Percent(s.effectDoorStrength), 1);
            End(list, box, 6);

            box = Begin(list, 15, "WX_SectionExperimentalPlay");
            box.Label("WX_ExperimentalPlayNote".Translate(), -1f, (string)null);
            box.Gap(4f);
            Check(box, "WX_UseUpkeep", ref s.useUpkeep);
            End(list, box, 15);

            box = Begin(list, 8, "WX_SectionMods");
            Check(box, "WX_RimTalk", ref s.rimTalkContext);
            End(list, box, 8);
        }

        private static void Advanced(Listing_Standard list, WeatheringSettings s)
        {
            Listing_Standard box = Begin(list, 9, "WX_SectionExperimental");
            box.Label("WX_ExperimentalNote".Translate(), -1f, (string)null);
            box.Gap(4f);
            Check(box, "WX_LooseChunks", ref s.looseChunks);
            Check(box, "WX_LooseBones", ref s.looseBones);
            End(list, box, 9);

            box = Begin(list, 16, "WX_SectionLoading");
            Check(box, "WX_Preload", ref s.preload);
            CacheLimit(box, s);
            End(list, box, 16);

            string info = DebugInfo();
            box = Begin(list, 13, "WX_SectionDebugTools");
            box.Label("WX_DebugToolsNote".Translate(), -1f, (string)null);
            box.Gap(4f);
            Rect row = box.GetRect(RowHeight);
            var at = new Rect(row.x, row.y, 240f, RowHeight - 2f);
            TooltipHandler.TipRegion(at, "WX_DebugRedrawTip".Translate());
            if (Widgets.ButtonText(at, "WX_DebugRedraw".Translate())) Tuning.Set(Tuning.Current);
            at.x += 252f;
            TooltipHandler.TipRegion(at, "WX_DebugClearCacheTip".Translate());
            if (Widgets.ButtonText(at, "WX_DebugClearCache".Translate()))
            {
                WeatheringMod.ClearCache();
                Tuning.Set(Tuning.Current);
                diskCountedAt = -100f;
            }
            at.x += 252f;
            TooltipHandler.TipRegion(at, "WX_DebugCopyTip".Translate());
            if (Widgets.ButtonText(at, "WX_DebugCopy".Translate())) GUIUtility.systemCopyBuffer = info;
            box.GapLine(10f);
            bool playing = CanResetMap();
            box.Label((playing ? "WX_ResetMapNote" : "WX_ResetMapNoMap").Translate(), -1f, (string)null);
            box.Gap(4f);
            row = box.GetRect(RowHeight);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x, row.y, 236f, row.height), "WX_ResetMap".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            at = new Rect(row.x + 252f, row.y, 240f, RowHeight - 2f);
            TooltipHandler.TipRegion(at, "WX_ResetMapOwnedTip".Translate());
            if (Widgets.ButtonText(at, "WX_ResetMapOwned".Translate(), true, true, playing)) AskResetMap(true);
            at.x += 252f;
            TooltipHandler.TipRegion(at, "WX_ResetMapAllTip".Translate());
            if (Widgets.ButtonText(at, "WX_ResetMapAll".Translate(), true, true, playing)) AskResetMap(false);
            End(list, box, 13);

            box = Begin(list, 12, "WX_SectionDebugInfo");
            box.Label(new TaggedString(info), -1f, (string)null);
            End(list, box, 12);

            box = Begin(list, 14, "WX_SectionTrials");
            box.Label("WX_TrialsNote".Translate(), -1f, (string)null);
            box.Gap(4f);
            Check(box, "WX_SoftMarks", ref s.softMarks);
            End(list, box, 14);
        }

        internal static bool CanResetMap()
        {
            return Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null
                && global::Weathering.Upkeep.MapComponent_WeatheringUpkeep.For(Find.CurrentMap) != null;
        }

        internal static void AskResetMap(bool ownedOnly)
        {
            if (!CanResetMap()) return;
            Map map = Find.CurrentMap;
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation((ownedOnly ? "WX_ResetMapConfirmOwned" : "WX_ResetMapConfirmAll").Translate(), () => ResetMap(map, ownedOnly), true));
        }

        private static void ResetMap(Map map, bool ownedOnly)
        {
            try
            {
                global::Weathering.Upkeep.MapComponent_WeatheringUpkeep record = map != null ? global::Weathering.Upkeep.MapComponent_WeatheringUpkeep.For(map) : null;
                if (record == null) return;
                int count = record.ResetAll(ownedOnly);
                Messages.Message("WX_ResetMapDone".Translate(count.ToString()), MessageTypeDefOf.TaskCompletion, false);
            }
            catch (Exception e)
            {
                Log.Error("[Weathering] Resetting the weathering of the map failed: " + e);
            }
        }

        private static string DebugInfo()
        {
            float now = Time.realtimeSinceStartup;
            if (diskBytes < 0 || now - diskCountedAt > 2f)
            {
                diskBytes = global::Weathering.Render.MapCache.DiskBytes();
                diskCountedAt = now;
            }
            WeatheringMod mod = LoadedModManager.GetMod<WeatheringMod>();
            string version = mod != null && mod.Content != null && mod.Content.ModMetaData != null ? mod.Content.ModMetaData.ModVersion : null;
            if (string.IsNullOrEmpty(version)) version = "?";
            bool shader = global::Weathering.Render.OverlayMaterials.OutlineShader != null;
            int ready = global::Weathering.Render.MapCache.CountOutline(global::Weathering.Render.MapCache.State.Ready);
            int busy = global::Weathering.Render.MapCache.CountOutline(global::Weathering.Render.MapCache.State.Queued) + global::Weathering.Render.MapCache.CountOutline(global::Weathering.Render.MapCache.State.Working);
            int failed = global::Weathering.Render.MapCache.CountOutline(global::Weathering.Render.MapCache.State.Failed);
            return "WX_DebugVersion".Translate(version) + "\n"
                + "WX_DebugShader".Translate((shader ? "WX_DebugOk" : "WX_DebugMissing").Translate()) + "\n"
                + "WX_DebugMaps".Translate(ready.ToString(), busy.ToString(), failed.ToString()) + "\n"
                + "WX_DebugCache".Translate((diskBytes / 1048576f).ToString("0.0"));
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

        internal static void Check(Listing_Standard list, string key, ref bool value, int depth = 0)
        {
            lines++;
            Rect row = list.GetRect(RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            TooltipHandler.TipRegion(row, (key + "Tip").Translate());
            float x = depth * ChildIndent;
            Widgets.CheckboxLabeled(new Rect(row.x + x, row.y, LabelWidth - 40f - x, row.height), key.Translate(), ref value, false, null, null, false, false);
        }

        private static string cacheBuffer;

        private static void CacheLimit(Listing_Standard list, WeatheringSettings s)
        {
            Check(list, "WX_CacheAuto", ref s.cacheAuto);
            Rect row = list.GetRect(RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            TooltipHandler.TipRegion(row, "WX_CacheLimitTip".Translate(CacheCapRule.LeastMb, CacheCapRule.MostMb));
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x, row.y, LabelWidth, row.height), "WX_CacheLimit".Translate());
            var field = new Rect(row.x + LabelWidth, row.y + 3f, 160f, row.height - 6f);
            if (s.cacheAuto)
            {
                Widgets.Label(field, "WX_CacheMb".Translate(WeatheringSettings.AutoCacheMb()));
                Text.Anchor = TextAnchor.UpperLeft;
                cacheBuffer = null;
                return;
            }
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.TextFieldNumeric(field, ref s.cacheMb, ref cacheBuffer, 0f, CacheCapRule.MostMb);
            if (s.cacheMb < CacheCapRule.LeastMb)
            {
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(field.xMax + 10f, row.y, row.width - LabelWidth - 170f, row.height), "WX_CacheMbUsed".Translate(CacheCapRule.Clamp(s.cacheMb)));
                Text.Anchor = TextAnchor.UpperLeft;
            }
        }

        private static float Slider(Listing_Standard list, string key, float value, float min, float max, float step, string shown, int depth = 0)
        {
            lines++;
            Rect row = list.GetRect(RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            TooltipHandler.TipRegion(row, (key + "Tip").Translate());
            Text.Anchor = TextAnchor.MiddleLeft;
            float x = depth * ChildIndent;
            Widgets.Label(new Rect(row.x + x, row.y, LabelWidth - x, row.height), key.Translate());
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

        internal static string PressChoiceKey;
        internal static int PressChoiceValue;

        internal static int Choice(Listing_Standard list, string key, int value, string[] keys, int depth = 0, bool orNone = false)
        {
            if (PressChoiceKey == key)
            {
                PressChoiceKey = null;
                if (PressChoiceValue >= 0 && PressChoiceValue < keys.Length) value = PressChoiceValue;
            }
            lines++;
            Rect row = list.GetRect(RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            float x = depth * ChildIndent;
            var name = new Rect(row.x + x, row.y, LabelWidth - x, row.height);
            TooltipHandler.TipRegion(name, (key + "Tip").Translate());
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(name, key.Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            float cell = (row.width - LabelWidth) / keys.Length;
            if (value < 0 || value >= keys.Length) value = orNone ? -1 : 0;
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
            float picked = Cell(cells, 0, cell, strength, 2f, on);
            float density = Cell(cells, 1, cell, s.markDensity[mark], ColourRule.Most, on);
            float vivid = Cell(cells, 2, cell, s.markVivid[mark], ColourRule.Most, on);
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
            float picked = Sliders.Draw(slider, ++sliders, value, min, max, step);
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

        private static float Cell(Rect cells, int column, float width, float value, float most = MaterialRule.Most, bool active = true)
        {
            var area = new Rect(cells.x + column * width + 8f, cells.y, width - 12f, cells.height);
            var slider = new Rect(area.x, area.y + (area.height - 18f) / 2f, area.width - 50f, 18f);
            float picked = Sliders.Draw(slider, ++sliders, value, 0f, most, 0.05f, active);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(area.xMax - 48f, area.y, 48f, area.height), Percent(picked));
            Text.Anchor = TextAnchor.UpperLeft;
            return Mathf.Round(picked * 20f) / 20f;
        }
    }
}
