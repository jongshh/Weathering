using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Weathering.Upkeep
{
    internal static class RestoreGizmo
    {
        internal static bool Wanted = true;

        private static Designator_RestoreAppearance tool;
        private static List<Designator> seenList;
        private static int seenCount = -1;
        private static bool seenWanted;

        internal static bool Present;
        internal static bool PressNow;

        internal static void Key()
        {
            try
            {
                KeyBindingDef key = UpkeepDefs.Key;
                if (key == null || !UpkeepSwitch.Enabled || UpkeepDefs.Designation == null) return;
                bool pressed = PressNow;
                PressNow = false;
                if (!pressed)
                {
                    Event now = Event.current;
                    if (now == null || now.type != EventType.KeyDown) return;
                    if (GUIUtility.keyboardControl != 0 || Find.WindowStack.AnyWindowAbsorbingAllInput) return;
                    if (!key.KeyDownEvent) return;
                }
                DesignatorManager manager = Find.DesignatorManager;
                if (manager == null || manager.SelectedDesignator is Designator_RestoreAppearance) return;
                if (tool == null) tool = new Designator_RestoreAppearance();
                if (Current.Game != null && Current.Game.Rules != null && !Current.Game.Rules.DesignatorAllowed(tool)) return;
                if (!pressed && Wanted)
                {
                    List<object> selected = Find.Selector.SelectedObjectsListForReading;
                    for (int i = 0; i < selected.Count; i++)
                    {
                        var thing = selected[i] as Thing;
                        if (thing != null && tool.CanDesignateThing(thing).Accepted) return;
                    }
                }
                manager.Select(tool);
                if (!pressed) Event.current.Use();
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] The key of the Restore Appearance order failed: " + e, 0x57580902);
            }
        }

        internal static void Keep()
        {
            try
            {
                MapInterface view = Find.MapUI;
                ReverseDesignatorDatabase database = view != null ? Find.ReverseDesignatorDatabase : null;
                if (database == null) return;
                List<Designator> list = database.AllDesignators;
                if (list == null) return;
                bool wanted = Wanted && UpkeepSwitch.Enabled && UpkeepDefs.Designation != null;
                if (ReferenceEquals(list, seenList) && list.Count == seenCount && wanted == seenWanted) return;

                int at = -1;
                for (int i = 0; i < list.Count; i++)
                    if (list[i] is Designator_RestoreAppearance) at = i;
                if (wanted && at < 0)
                {
                    if (tool == null) tool = new Designator_RestoreAppearance();
                    if (Current.Game == null || Current.Game.Rules == null || Current.Game.Rules.DesignatorAllowed(tool)) list.Add(tool);
                }
                else if (!wanted && at >= 0)
                {
                    list.RemoveAt(at);
                }
                seenList = list;
                seenCount = list.Count;
                seenWanted = wanted;
                Present = false;
                for (int i = 0; i < list.Count; i++)
                    if (list[i] is Designator_RestoreAppearance) Present = true;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] The Restore Appearance button could not be put on selected buildings: " + e, 0x57580520);
            }
        }
    }
}
