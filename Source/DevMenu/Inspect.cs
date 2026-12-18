using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Model;
using Weathering.Render;
using Weathering.Sources;

namespace Weathering.DevMenu
{
    internal static class Inspect
    {
        private static readonly string[] Kinds = { "moss", "stains", "soot", "rust", "sand", "ivy" };
        private static readonly List<SootSource> sootSources = new List<SootSource>();

        internal static string Cell(Map map, IntVec3 cell)
        {
            var text = new StringBuilder();
            MapDrawLayer_WeatheringDriver driver = MapDrawLayer_WeatheringDriver.For(map);
            if (driver == null) return "The mod does not draw on this map.";
            MapDrawLayer_WeatheringDriver.Moment moment = driver.Now();
            MapFacts facts = moment.facts;
            Tuning tuning = Tuning.Current;
            text.Append("Cell ").Append(cell).Append(": ").Append(Weatherable.PlaceOf(map, cell)).Append(", map of ").Append(Weatherable.OwnerOf(map));
            if (!tuning.enabled) text.Append(". Weathering is switched off in the settings");
            text.Append('\n');
            text.Append("Climate: wetness ").Append(Share(facts.wetness)).Append(", warmth ").Append(Share(facts.warmth))
                .Append(", dryness ").Append(Share(facts.dryness)).Append(", heat ").Append(Share(facts.heat))
                .Append(facts.sandless ? ", no sand about" : ", sand about").Append(facts.airless ? ", airless" : "")
                .Append(facts.underground ? ", underground" : "").Append('\n');
            text.Append("Update period ").Append(tuning.updateDays.ToString("0.#")).Append(" days; amounts are those of its start, before the period memory and the weather.\n");

            var seen = new HashSet<int>();
            List<Thing> here = map.thingGrid.ThingsListAtFast(cell);
            bool any = false;
            for (int i = 0; i < here.Count; i++)
            {
                var building = here[i] as Building;
                if (building == null || !seen.Add(building.thingIDNumber)) continue;
                text.Append('\n');
                OneBuilding(text, map, building, driver, moment);
                any = true;
            }
            any |= Ground(text, map, cell, moment);
            for (int i = 0; i < here.Count; i++)
            {
                Thing thing = here[i];
                if (thing is Building) continue;
                any |= Loose(text, map, cell, thing, moment);
            }
            if (!any) text.Append("\nNothing here weathers.\n");
            return text.ToString();
        }

        private static void OneBuilding(StringBuilder text, Map map, Building building, MapDrawLayer_WeatheringDriver driver, MapDrawLayer_WeatheringDriver.Moment moment)
        {
            ThingDef def = building.def;
            text.Append(building.LabelCap).Append(" (").Append(def.defName).Append(", ").Append(ModOf(def)).Append(", id ").Append(building.thingIDNumber).Append(")\n");
            string why;
            Weatherable.Kind kind = Weatherable.Classify(def, out why);
            text.Append("  Drawn: ").Append(DefList.Describe(kind, why)).Append('\n');
            Func<ThingDef, bool> leftOut = WeatheringModel.LeftOut;
            if (leftOut != null && leftOut(def)) text.Append("  Left out: by the player's settings or by its def.\n");
            if (Weatherable.KindOf(def) == Weatherable.Kind.None) return;

            Place place;
            bool shows = Weatherable.MostOpenPlace(building, out place);
            Owner owner = Weatherable.OwnerOf(building);
            text.Append("  Owner: ").Append(owner).Append(". Weighed at: ").Append(shows ? place.ToString() : "no open side").Append('\n');
            if (!shows) return;
            AmountInput input = WeatheringModel.InputFor(building, place, moment.facts, moment.epochTick);
            text.Append("  Age: ").Append(input.ancient ? "counts as fully aged (stood with the map)" : input.ageDays.ToString("0.#") + " days");
            if (input.start > 0f) text.Append(", began at ").Append(Share(input.start)).Append(" of full ageing");
            if (input.shipped) text.Append(", moss and sand from the landing ").Append(input.landedDays.ToString("0.#")).Append(" days ago");
            text.Append('\n');
            MaterialFactors made = WeatheringModel.MaterialOf(building);
            text.Append("  Material").Append(building.Stuff != null ? " (" + building.Stuff.defName + ")" : "").Append(": moss x").Append(made.moss.ToString("0.##"))
                .Append(", stains x").Append(made.grime.ToString("0.##")).Append(", rust x").Append(made.rust.ToString("0.##"))
                .Append(", sand x").Append(made.dust.ToString("0.##")).Append('\n');
            Amounts natural = WeatheringModel.AmountsFor(building, place, moment.facts, moment.epochTick);
            sootSources.Clear();
            SootFacts.Collect(map, CellRect.CenteredOn(building.Position, Mathf.CeilToInt(SootRule.MaxDistance)), moment.facts, sootSources);
            byte soot = WeatheringModel.SootFor(building, building.Position, sootSources, moment.facts, moment.epochTick, false);
            sootSources.Clear();
            Amounts edited = WeatheringModel.Edited(building, place, moment.facts, natural);
            edited.soot = soot;
            text.Append("  Amounts: ").Append(Format(natural, false)).Append('\n');
            Edit edit = Edits.OfThing(map, building.thingIDNumber);
            if (edit != null)
            {
                text.Append("  Added and taken: ").Append(Describe(edit)).Append('\n');
                text.Append("  With them: ").Append(Format(edited, true)).Append('\n');
            }
            else text.Append("  Soot here: ").Append(Percent(soot)).Append('\n');
            text.Append("  Marks drawn on it now: ").Append(driver.Marked.Contains(building.thingIDNumber) ? "yes" : "no").Append('\n');
        }

        private static bool Ground(StringBuilder text, Map map, IntVec3 cell, MapDrawLayer_WeatheringDriver.Moment moment)
        {
            TerrainDef terrain = map.terrainGrid.TerrainAt(cell);
            TerrainDef foundation = map.terrainGrid.FoundationAt(cell);
            bool bridge = (terrain != null && terrain.bridge) || (foundation != null && foundation.bridge);
            bool floor = terrain != null && terrain.IsFloor && !terrain.bridge;
            if (!bridge && !floor) return false;
            Edit edit = Edits.OfCell(map, cell);
            Place place = Weatherable.PlaceOf(map, cell);
            text.Append('\n');
            if (floor)
            {
                text.Append("Floor ").Append(terrain.LabelCap).Append(" (").Append(terrain.defName).Append(", ").Append(ModOf(terrain)).Append(")\n");
                Func<TerrainDef, bool> leftOut = FloorFacts.LeftOut;
                if (leftOut != null && leftOut(terrain)) text.Append("  Left out: by the player's settings or by its def.\n");
                Func<Map, IntVec3, int> laid = MapFacts.FloorLaidTick;
                int tick = laid != null ? laid(map, cell) : -1;
                text.Append("  Laid: ").Append(tick >= 0 ? Schedule.AgeDays(moment.epochTick, tick).ToString("0.#") + " days ago" : "not noted (with the map or before the mod)")
                    .Append(". It takes what the nearest wall within ").Append(FloorRule.Radius).Append(" cells shows.\n");
            }
            if (bridge)
            {
                TerrainDef which = foundation != null && foundation.bridge ? foundation : terrain;
                text.Append("Bridge ").Append(which.LabelCap).Append(" (").Append(which.defName).Append(", ").Append(ModOf(which)).Append(")\n");
                Amounts natural = WeatheringModel.AmountsForBridge(map, cell, place, moment.facts, moment.epochTick);
                text.Append("  Amounts: ").Append(Format(natural, false)).Append('\n');
            }
            if (edit != null) text.Append("  Added and taken on the cell: ").Append(Describe(edit)).Append('\n');
            return true;
        }

        private static bool Loose(StringBuilder text, Map map, IntVec3 cell, Thing thing, MapDrawLayer_WeatheringDriver.Moment moment)
        {
            Tuning tuning = Tuning.Current;
            LooseFacts.Chunk chunk = LooseFacts.ChunkOf(thing.def);
            var corpse = thing as Corpse;
            if (chunk == LooseFacts.Chunk.None && corpse == null) return false;
            text.Append('\n').Append(thing.LabelCap).Append(" (").Append(thing.def.defName).Append(", ").Append(ModOf(thing.def)).Append(")\n");
            if (chunk != LooseFacts.Chunk.None && !tuning.looseChunks)
            {
                text.Append("  Chunks are switched off (experimental, in the settings).\n");
                return true;
            }
            if (corpse != null && (!tuning.looseBones || !BonesFacts.IsBones(corpse)))
            {
                text.Append(tuning.looseBones ? "  Not bones yet.\n" : "  Bones are switched off (experimental, in the settings).\n");
                return true;
            }
            Place place = Weatherable.PlaceOf(map, cell);
            int placed = corpse != null ? LooseFacts.PlacedOfCorpse(corpse, moment.facts) : LooseFacts.PlacedOf(thing, moment.facts);
            MaterialKind kind = chunk == LooseFacts.Chunk.Slag ? MaterialKind.RustingMetal : MaterialKind.Stone;
            Amounts natural = WeatheringModel.AmountsForLoose(thing.def, kind, map, cell, place, moment.facts, moment.epochTick, placed);
            text.Append("  Amounts: ").Append(Format(natural, false)).Append('\n');
            Edit edit = Edits.OfCell(map, cell);
            if (edit != null) text.Append("  Added and taken on the cell: ").Append(Describe(edit)).Append('\n');
            return true;
        }

        private static string Format(Amounts amounts, bool withSoot)
        {
            var text = new StringBuilder();
            text.Append("moss ").Append(Percent(amounts.moss)).Append(", stains ").Append(Percent(amounts.grime));
            if (withSoot) text.Append(", soot ").Append(Percent(amounts.soot));
            text.Append(", rust ").Append(Percent(amounts.rust)).Append(", sand ").Append(Percent(amounts.dust)).Append(", ivy ").Append(Percent(amounts.ivy));
            return text.ToString();
        }

        internal static string Describe(Edit edit)
        {
            var text = new StringBuilder();
            for (int c = 0; c < Edit.Channels; c++)
            {
                if (edit.shift[c] == 0 && edit.low[c] == 0 && edit.high[c] == 255) continue;
                if (text.Length > 0) text.Append(", ");
                text.Append(Kinds[c]).Append(' ').Append(edit.shift[c] >= 0 ? "+" : "").Append(Mathf.RoundToInt(edit.shift[c] / 2.55f)).Append('%');
                if (edit.low[c] != 0 || edit.high[c] != 255) text.Append(" (kept within ").Append(Percent(edit.low[c])).Append("..").Append(Percent(edit.high[c])).Append(')');
            }
            if (edit.AgeTouched)
            {
                if (text.Length > 0) text.Append(", ");
                float days = edit.ageShift / (float)Schedule.TicksPerDay;
                text.Append("age ").Append(days >= 0f ? "+" : "").Append(days.ToString("0.#")).Append(" days");
                if (edit.ageLow > 0) text.Append(" (at least ").Append((edit.ageLow / (float)Schedule.TicksPerDay).ToString("0.#")).Append(" days)");
            }
            return text.Length > 0 ? text.ToString() : "nothing";
        }

        private static string Percent(byte value)
        {
            return Mathf.RoundToInt(value / 2.55f) + "%";
        }

        private static string Share(float value)
        {
            return Mathf.RoundToInt(value * 100f) + "%";
        }

        internal static string ModOf(Def def)
        {
            return def.modContentPack != null ? def.modContentPack.Name : "no mod";
        }
    }
}
