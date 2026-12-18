using System;
using System.Collections.Generic;
using LudeonTK;
using Verse;
using Weathering.Core;

namespace Weathering.DevMenu
{
    internal static class WeatheringDevMenu
    {
        private const string Category = "Weathering";
        private static readonly string[] Kinds = { "Moss", "Stains", "Soot", "Rust", "Sand dust", "Ivy" };
        private static readonly int[] AgeSteps = { 1, 5, 15, 30, 60, 120 };

        [DebugAction(Category, "Add weathering...", allowedGameStates = AllowedGameStates.PlayingOnMap, displayPriority = 1000)]
        private static List<DebugActionNode> AddWeathering()
        {
            return Steps(1);
        }

        [DebugAction(Category, "Remove weathering...", allowedGameStates = AllowedGameStates.PlayingOnMap, displayPriority = 999)]
        private static List<DebugActionNode> RemoveWeathering()
        {
            return Steps(-1);
        }

        [DebugAction(Category, "Weathering tools...", allowedGameStates = AllowedGameStates.PlayingOnMap, displayPriority = 998)]
        private static List<DebugActionNode> WeatheringTools()
        {
            var nodes = new List<DebugActionNode>();
            nodes.Add(new DebugActionNode("Inspect cell", DebugActionType.ToolMap, () => Safely("Inspecting a cell", () =>
            {
                Map map = Find.CurrentMap;
                IntVec3 cell = UI.MouseCell();
                if (map != null && cell.InBounds(map)) Find.WindowStack.Add(new TextWindow("Weathering at " + cell, Inspect.Cell(map, cell)));
            })));
            nodes.Add(new DebugActionNode("Undo added and removed weathering (this map)", DebugActionType.Action, () => Safely("Undoing the edits", () =>
            {
                Map map = Find.CurrentMap;
                Tell("Undone: " + MenuEdits.Undo(map) + " edited things and cells.");
            })));
            nodes.Add(new DebugActionNode("Rebake weathering (this map)", DebugActionType.Action, () => Safely("Rebaking", () =>
            {
                MenuEdits.Rebake(Find.CurrentMap);
                Tell("The weathering of this map is baked again over the next frames.");
            })));
            nodes.Add(new DebugActionNode("List weathered defs", DebugActionType.Action, () => Safely("Listing the defs", () =>
            {
                Find.WindowStack.Add(new TextWindow("Weathered defs", DefList.Text()));
            })));
            return nodes;
        }

        private static List<DebugActionNode> Steps(int sign)
        {
            var nodes = new List<DebugActionNode>();
            nodes.Add(Kind("All", EditRule.All, sign));
            for (int c = 0; c < Kinds.Length; c++) nodes.Add(Kind(Kinds[c], c, sign));
            var age = new DebugActionNode("Age");
            for (int i = 0; i < AgeSteps.Length; i++)
            {
                int days = AgeSteps[i];
                string label = (sign > 0 ? "+" : "-") + days + (days == 1 ? " day" : " days");
                int ticks = sign * days * Schedule.TicksPerDay;
                age.AddChild(Pick(label, "Age " + label, area => MenuEdits.Age(Find.CurrentMap, area, ticks)));
            }
            nodes.Add(age);
            return nodes;
        }

        private static DebugActionNode Kind(string name, int channel, int sign)
        {
            var node = new DebugActionNode(name);
            for (int percent = 10; percent <= 100; percent += 10)
            {
                string label = (sign > 0 ? "+" : "-") + percent + "%";
                int step = EditRule.Step(sign * percent);
                node.AddChild(Pick(label, name + " " + label, area => MenuEdits.Change(Find.CurrentMap, area, channel, step, name + " " + label)));
            }
            return node;
        }

        private static DebugActionNode Pick(string label, string tool, Action<CellRect> apply)
        {
            var node = new DebugActionNode(label);
            node.AddChild(new DebugActionNode("Rect", DebugActionType.Action, () =>
                DebugToolsGeneral.GenericRectTool(tool, area => Safely(tool, () => apply(area)), false)));
            node.AddChild(new DebugActionNode("Cell", DebugActionType.ToolMap, () => Safely(tool, () =>
            {
                Map map = Find.CurrentMap;
                IntVec3 cell = UI.MouseCell();
                if (map != null && cell.InBounds(map)) apply(CellRect.SingleCell(cell));
            })));
            return node;
        }

        internal static void Tell(string text)
        {
            Messages.Message("[Weathering] " + text, RimWorld.MessageTypeDefOf.SilentInput, false);
        }

        private static void Safely(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.Error("[Weathering] " + what + " from the developer menu failed: " + e);
            }
        }
    }
}
