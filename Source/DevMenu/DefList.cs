using System;
using System.Collections.Generic;
using System.Text;
using Verse;
using Weathering.Model;
using Weathering.Sources;

namespace Weathering.DevMenu
{
    internal static class DefList
    {
        internal static string Text()
        {
            var byMod = new SortedDictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var counts = new int[5];
            int leftOutCount = 0;
            Func<ThingDef, bool> leftOut = WeatheringModel.LeftOut;
            List<ThingDef> defs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < defs.Count; i++)
            {
                ThingDef def = defs[i];
                if (def.category != ThingCategory.Building || def.building == null || def.IsFrame || def.IsBlueprint) continue;
                string why;
                Weatherable.Kind kind = Weatherable.Classify(def, out why);
                counts[(int)kind]++;
                bool left = kind != Weatherable.Kind.None && leftOut != null && leftOut(def);
                if (left) leftOutCount++;
                Add(byMod, Inspect.ModOf(def), "  " + def.defName + " (" + def.label + "): " + Describe(kind, why) + (left ? "; left out by the settings or its def" : ""));
            }
            Func<TerrainDef, bool> floorOut = FloorFacts.LeftOut;
            List<TerrainDef> terrains = DefDatabase<TerrainDef>.AllDefsListForReading;
            int floors = 0;
            for (int i = 0; i < terrains.Count; i++)
            {
                TerrainDef terrain = terrains[i];
                if (!terrain.IsFloor && !terrain.bridge) continue;
                floors++;
                bool left = floorOut != null && floorOut(terrain);
                Add(byMod, Inspect.ModOf(terrain), "  " + terrain.defName + " (" + terrain.label + "): " + (terrain.bridge ? "bridge, weathers by itself" : "laid floor, takes from its walls")
                    + (left ? "; left out by the settings or its def" : ""));
            }

            var text = new StringBuilder();
            text.Append("Building defs: ").Append(counts[(int)Weatherable.Kind.Wall]).Append(" walls, ")
                .Append(counts[(int)Weatherable.Kind.Printed]).Append(" baked along their outline, ")
                .Append(counts[(int)Weatherable.Kind.Realtime]).Append(" drawn every frame, ")
                .Append(counts[(int)Weatherable.Kind.Door]).Append(" doors, ")
                .Append(counts[(int)Weatherable.Kind.None]).Append(" not weathered; ")
                .Append(leftOutCount).Append(" of the weathered left out. Floors and bridges: ").Append(floors).Append(".\n");
            text.Append("Turrets and spinning parts are found among the baked and followed on top. A building drawn by a mod's own code is followed where it calls the game's drawing.\n");
            foreach (KeyValuePair<string, List<string>> mod in byMod)
            {
                text.Append('\n').Append(mod.Key).Append(" (").Append(mod.Value.Count).Append(")\n");
                mod.Value.Sort(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < mod.Value.Count; i++) text.Append(mod.Value[i]).Append('\n');
            }
            return text.ToString();
        }

        internal static string Describe(Weatherable.Kind kind, string why)
        {
            switch (kind)
            {
                case Weatherable.Kind.Wall: return "wall, marks on its open sides";
                case Weatherable.Kind.Printed: return "baked along the outline of its picture";
                case Weatherable.Kind.Realtime: return "drawn every frame along its outline";
                case Weatherable.Kind.Door: return "door, drawn every frame on its panels";
                default: return "not weathered (" + why + ")";
            }
        }

        private static void Add(SortedDictionary<string, List<string>> byMod, string mod, string line)
        {
            List<string> lines;
            if (!byMod.TryGetValue(mod, out lines))
            {
                lines = new List<string>();
                byMod[mod] = lines;
            }
            lines.Add(line);
        }
    }
}
