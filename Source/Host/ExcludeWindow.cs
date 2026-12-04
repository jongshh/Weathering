using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using Weathering.Sources;

namespace Weathering.Host
{
    internal sealed class ExcludeWindow : Window
    {
        private const float RowHeight = 30f;

        private sealed class Entry
        {
            public ThingDef def;
            public string name;
            public string label;
            public string search;
            public int order;
            public int group;
        }

        private struct Row
        {
            public int group;
            public Entry entry;
        }

        private readonly WeatheringSettings settings;
        private readonly HashSet<string> chosen = new HashSet<string>();
        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<string> groupNames = new List<string>();
        private readonly List<Row> rows = new List<Row>();
        private readonly HashSet<int> open = new HashSet<int>();
        private readonly HashSet<ThingDef> noIcon = new HashSet<ThingDef>();
        private int[] found = new int[0], foundChosen = new int[0];
        private string search = "";
        private string filteredSearch = "";
        private bool onlyChosen, filteredOnlyChosen;
        private bool stale;
        private bool dirty;
        private Vector2 scroll;

        internal int Draws;
        internal int RowCount { get { return rows.Count; } }
        internal int EntryCount { get { return entries.Count; } }
        internal int GroupCount { get { return groupNames.Count; } }
        internal int ChosenCount { get { return chosen.Count; } }
        internal int FoundCount
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < found.Length; i++) sum += found[i];
                return sum;
            }
        }

        internal void Search(string text, bool only)
        {
            search = text ?? "";
            onlyChosen = only;
            Filter(true);
        }

        internal void Open(int group, bool opened)
        {
            if (group < 0 || group >= groupNames.Count) return;
            if (opened) open.Add(group);
            else open.Remove(group);
            Filter(false);
        }

        public override Vector2 InitialSize
        {
            get { return new Vector2(Mathf.Min(840f, UI.screenWidth - 20f), Mathf.Min(740f, UI.screenHeight - 20f)); }
        }

        internal ExcludeWindow(WeatheringSettings settings)
        {
            this.settings = settings;
            doCloseX = true;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            if (settings.excluded != null)
                for (int i = 0; i < settings.excluded.Count; i++)
                    if (!string.IsNullOrEmpty(settings.excluded[i])) chosen.Add(settings.excluded[i]);
            Gather();
            Filter(true);
        }

        private void Gather()
        {
            var modOrder = new Dictionary<ModContentPack, int>();
            List<ModContentPack> mods = LoadedModManager.RunningModsListForReading;
            for (int i = 0; i < mods.Count; i++) modOrder[mods[i]] = i;
            int noMod = mods.Count, missing = mods.Count + 1;
            var listed = new HashSet<string>();
            var names = new Dictionary<int, string>();

            List<ThingDef> defs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < defs.Count; i++)
            {
                ThingDef def = defs[i];
                try
                {
                    if (def == null || def.category != ThingCategory.Building || string.IsNullOrEmpty(def.defName)) continue;
                    if (Weatherable.KindOf(def) == Weatherable.Kind.None) continue;
                    int order;
                    if (def.modContentPack == null || !modOrder.TryGetValue(def.modContentPack, out order)) order = noMod;
                    if (!names.ContainsKey(order)) names[order] = order == noMod ? (string)"WX_ExcludeNoMod".Translate() : def.modContentPack.Name;
                    entries.Add(Made(def, def.defName, order, names[order]));
                    listed.Add(def.defName);
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("[Weathering] A building def could not be put on the list of buildings to leave out. It is not shown there: " + e, 0x57580700 ^ i);
                }
            }
            foreach (string name in chosen)
            {
                if (listed.Contains(name)) continue;
                if (!names.ContainsKey(missing)) names[missing] = "WX_ExcludeMissing".Translate();
                entries.Add(Made(DefDatabase<ThingDef>.GetNamedSilentFail(name), name, missing, names[missing]));
            }

            entries.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.Compare(a.label, b.label, StringComparison.CurrentCultureIgnoreCase));
            int last = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].order != last)
                {
                    last = entries[i].order;
                    groupNames.Add(names[last]);
                }
                entries[i].group = groupNames.Count - 1;
            }
            found = new int[groupNames.Count];
            foundChosen = new int[groupNames.Count];
        }

        private static Entry Made(ThingDef def, string name, int order, string modName)
        {
            string label = def != null && !string.IsNullOrEmpty(def.label) ? (string)def.LabelCap : name;
            return new Entry
            {
                def = def,
                name = name,
                label = label,
                order = order,
                search = (label + " " + name + " " + modName).ToLowerInvariant(),
            };
        }

        private bool Finds(Entry entry, string needle)
        {
            if (needle.Length != 0 && !entry.search.Contains(needle)) return false;
            return !onlyChosen || chosen.Contains(entry.name);
        }

        private void Filter(bool searched)
        {
            filteredSearch = search;
            filteredOnlyChosen = onlyChosen;
            stale = false;
            string needle = (search ?? "").Trim().ToLowerInvariant();
            Array.Clear(found, 0, found.Length);
            for (int i = 0; i < entries.Count; i++)
                if (Finds(entries[i], needle)) found[entries[i].group]++;
            if (searched)
            {
                open.Clear();
                if (needle.Length != 0 || onlyChosen)
                    for (int g = 0; g < found.Length; g++)
                        if (found[g] > 0) open.Add(g);
            }
            rows.Clear();
            int last = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                if (found[entry.group] == 0) continue;
                if (entry.group != last)
                {
                    last = entry.group;
                    rows.Add(new Row { group = last });
                }
                if (open.Contains(entry.group) && Finds(entry, needle)) rows.Add(new Row { group = last, entry = entry });
            }
            Count();
        }

        private void Count()
        {
            string needle = (filteredSearch ?? "").Trim().ToLowerInvariant();
            Array.Clear(foundChosen, 0, foundChosen.Length);
            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                if (!chosen.Contains(entry.name)) continue;
                if (needle.Length != 0 && !entry.search.Contains(needle)) continue;
                foundChosen[entry.group]++;
            }
        }

        private void Apply()
        {
            var next = new List<string>(chosen);
            next.Sort(StringComparer.Ordinal);
            settings.excluded = next;
            ApiBridge.LeaveOut(next, true);
            dirty = true;
            Count();
        }

        public override void PreClose()
        {
            base.PreClose();
            if (!dirty || settings.Mod == null) return;
            try
            {
                settings.Write();
            }
            catch (Exception e)
            {
                Log.Warning("[Weathering] The list of buildings left out could not be written now. It is written when the settings are closed: " + e);
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            Draws++;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 30f, 34f), "WX_ExcludeTitle".Translate());
            Text.Font = GameFont.Small;
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            Widgets.Label(new Rect(inRect.x, inRect.y + 36f, inRect.width, 44f), "WX_ExcludeHow".Translate());
            GUI.color = Color.white;

            var line = new Rect(inRect.x, inRect.y + 86f, inRect.width, 30f);
            string searchLabel = "WX_ExcludeSearch".Translate();
            float labelWidth = Text.CalcSize(searchLabel).x + 8f;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(line.x, line.y, labelWidth, line.height), searchLabel);
            Text.Anchor = TextAnchor.UpperLeft;
            search = Widgets.TextField(new Rect(line.x + labelWidth, line.y + 2f, 220f, 26f), search ?? "");
            Widgets.CheckboxLabeled(new Rect(line.x + labelWidth + 236f, line.y, 200f, line.height), "WX_ExcludeOnlyChosen".Translate(), ref onlyChosen, false, null, null, false, false);
            var clear = new Rect(line.xMax - 180f, line.y, 180f, line.height);
            if (Widgets.ButtonText(clear, "WX_ExcludeClear".Translate()) && chosen.Count > 0)
            {
                chosen.Clear();
                Apply();
                stale = true;
            }
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(clear.x - 150f, line.y, 140f, line.height), "WX_ExcludeCount".Translate(chosen.Count.ToString()));
            Text.Anchor = TextAnchor.UpperLeft;

            if (search != filteredSearch || onlyChosen != filteredOnlyChosen)
            {
                Filter(true);
                scroll = Vector2.zero;
            }
            else if (stale)
            {
                Filter(false);
            }

            var box = new Rect(inRect.x, line.yMax + 8f, inRect.width, inRect.yMax - (line.yMax + 8f) - 46f);
            Widgets.DrawMenuSection(box);
            Rect outer = box.ContractedBy(4f);
            if (rows.Count == 0)
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(1f, 1f, 1f, 0.6f);
                Widgets.Label(outer, "WX_ExcludeNothing".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
            }
            else
            {
                var view = new Rect(0f, 0f, outer.width - 18f, rows.Count * RowHeight);
                bool changed = false;
                Widgets.BeginScrollView(outer, ref scroll, view, true);
                try
                {
                    int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / RowHeight));
                    int end = Mathf.Min(rows.Count, first + Mathf.CeilToInt(outer.height / RowHeight) + 1);
                    for (int i = first; i < end; i++)
                    {
                        var at = new Rect(0f, i * RowHeight, view.width, RowHeight);
                        changed |= rows[i].entry == null ? Head(at, rows[i].group) : Line(at, rows[i].entry);
                    }
                }
                finally
                {
                    Text.Anchor = TextAnchor.UpperLeft;
                    Text.Font = GameFont.Small;
                    Text.WordWrap = true;
                    GUI.color = Color.white;
                    Widgets.EndScrollView();
                }
                if (changed) Apply();
            }

            if (Widgets.ButtonText(new Rect(inRect.center.x - 80f, inRect.yMax - 36f, 160f, 36f), "CloseButton".Translate())) Close();
        }

        private bool Head(Rect at, int group)
        {
            Widgets.DrawBoxSolid(new Rect(at.x, at.y + 1f, at.width, at.height - 2f), new Color(1f, 1f, 1f, 0.07f));
            Widgets.DrawHighlightIfMouseover(at);
            bool opened = open.Contains(group);
            GUI.DrawTexture(new Rect(at.x + 5f, at.y + 6f, 18f, 18f), opened ? TexButton.Collapse : TexButton.Reveal);
            bool all = found[group] > 0 && foundChosen[group] >= found[group];
            var mark = new Rect(at.x + 28f, at.y + 3f, 24f, 24f);
            Mark(mark.x, mark.y, all ? Widgets.CheckboxOffTex : foundChosen[group] == 0 ? Widgets.CheckboxOnTex : Widgets.CheckboxPartialTex);
            TooltipHandler.TipRegion(mark, "WX_ExcludeGroupHint".Translate());
            Text.Anchor = TextAnchor.MiddleLeft;
            Text.WordWrap = false;
            Widgets.Label(new Rect(at.x + 60f, at.y, at.width - 60f - 110f, at.height), groupNames[group].Truncate(at.width - 60f - 110f));
            Text.Anchor = TextAnchor.MiddleRight;
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            Widgets.Label(new Rect(at.xMax - 108f, at.y, 100f, at.height), (found[group] - foundChosen[group]) + " / " + found[group]);
            GUI.color = Color.white;
            Text.WordWrap = true;
            Text.Anchor = TextAnchor.UpperLeft;

            if (Widgets.ButtonInvisible(new Rect(mark.x - 3f, at.y, mark.width + 6f, at.height)))
            {
                string needle = (filteredSearch ?? "").Trim().ToLowerInvariant();
                for (int i = 0; i < entries.Count; i++)
                {
                    Entry entry = entries[i];
                    if (entry.group != group || !Finds(entry, needle)) continue;
                    if (all) chosen.Remove(entry.name);
                    else chosen.Add(entry.name);
                }
                return true;
            }
            if (Widgets.ButtonInvisible(at))
            {
                if (opened) open.Remove(group);
                else open.Add(group);
                stale = true;
            }
            return false;
        }

        private static void Mark(float x, float y, Texture2D mark)
        {
            GUI.DrawTexture(new Rect(x, y, 24f, 24f), mark);
        }

        private bool Line(Rect at, Entry entry)
        {
            Widgets.DrawHighlightIfMouseover(at);
            bool left = chosen.Contains(entry.name);
            Mark(at.x + 52f, at.y + 3f, left ? Widgets.CheckboxOffTex : Widgets.CheckboxOnTex);
            if (entry.def != null && !noIcon.Contains(entry.def))
            {
                try
                {
                    Widgets.DefIcon(new Rect(at.x + 84f, at.y + 3f, 24f, 24f), entry.def);
                }
                catch (Exception e)
                {
                    noIcon.Add(entry.def);
                    GUI.color = Color.white;
                    Log.ErrorOnce("[Weathering] The icon of " + entry.name + " could not be drawn on the list of buildings to leave out. It is shown without one: " + e,
                        unchecked((int)0x57580780 ^ entry.def.shortHash));
                }
            }
            float nameWidth = Mathf.Min(300f, at.width * 0.4f);
            float labelWidth = at.width - 118f - nameWidth - 8f;
            Text.Anchor = TextAnchor.MiddleLeft;
            Text.WordWrap = false;
            Widgets.Label(new Rect(at.x + 118f, at.y, labelWidth, at.height), entry.label.Truncate(labelWidth));
            Text.Anchor = TextAnchor.MiddleRight;
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(1f, 1f, 1f, 0.5f);
            Widgets.Label(new Rect(at.xMax - nameWidth - 4f, at.y, nameWidth, at.height), entry.name.Truncate(nameWidth));
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.WordWrap = true;
            Text.Anchor = TextAnchor.UpperLeft;
            if (!Widgets.ButtonInvisible(at)) return false;
            if (left) chosen.Remove(entry.name);
            else chosen.Add(entry.name);
            return true;
        }
    }
}
