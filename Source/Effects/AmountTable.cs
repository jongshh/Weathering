using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Verse;
using Weathering.Core;
using Weathering.Model;
using Weathering.Sources;

namespace Weathering.Effects
{
    internal static class AmountTable
    {
        private sealed class Table
        {
            public readonly Dictionary<int, Amounts> amounts = new Dictionary<int, Amounts>();
            public readonly Dictionary<int, Amounts> placed = new Dictionary<int, Amounts>();
            public int epoch = int.MinValue;
            public int version = int.MinValue;
            public int serial = int.MinValue;
            public int epochTick;
            public MapFacts facts;
        }

        private static readonly ConditionalWeakTable<Map, Table> tables = new ConditionalWeakTable<Map, Table>();
        private static readonly object gate = new object();
        private static Map lastMap;
        private static Table last;
        private static int serial;
        private static bool working;

        internal static long Lookups, Computed;

        internal static void Clear()
        {
            serial++;
        }

        private static Table Of(Map map)
        {
            if (ReferenceEquals(map, lastMap)) return last;
            Table table = tables.GetOrCreateValue(map);
            lastMap = map;
            last = table;
            return table;
        }

        private static void Enter(Table table, Map map)
        {
            Tuning tuning = Tuning.Current;
            int period = Schedule.PeriodTicks(tuning.updateDays);
            TickManager ticks = Find.TickManager;
            int epoch = Schedule.Epoch(ticks != null ? ticks.TicksGame : 0, period);
            if (epoch == table.epoch && Tuning.Version == table.version && serial == table.serial) return;
            lock (gate) table.amounts.Clear();
            table.placed.Clear();
            table.epoch = epoch;
            table.version = Tuning.Version;
            table.serial = serial;
            table.epochTick = Schedule.EpochTick(epoch, period);
            table.facts = MapFacts.Read(map);
        }

        internal static Amounts For(Building building)
        {
            Map map = building.Map;
            if (map == null) return default(Amounts);
            if (!UnityData.IsInMainThread) return Elsewhere(map, building.thingIDNumber);
            if (working) return default(Amounts);
            Table table = Of(map);
            Enter(table, map);
            Lookups++;
            Amounts amounts;
            int id = building.thingIDNumber;
            if (table.amounts.TryGetValue(id, out amounts)) return amounts;
            working = true;
            try
            {
                Place place = Weatherable.PlaceOf(map, building.Position);
                amounts = Weatherable.KindOf(building.def) == Weatherable.Kind.None
                    ? default(Amounts)
                    : WeatheringModel.Edited(building, place, table.facts, WeatheringModel.AmountsFor(building, place, table.facts, table.epochTick));
                amounts.soot = 0;
            }
            finally
            {
                working = false;
            }
            Computed++;
            lock (gate) table.amounts[id] = amounts;
            return amounts;
        }

        internal static Amounts At(Building building, Place place)
        {
            Map map = building.Map;
            if (map == null || working || !UnityData.IsInMainThread) return default(Amounts);
            Table table = Of(map);
            Enter(table, map);
            Lookups++;
            Amounts amounts;
            int key = Places.Key(building.thingIDNumber, place);
            if (table.placed.TryGetValue(key, out amounts)) return amounts;
            working = true;
            try
            {
                amounts = Weatherable.KindOf(building.def) == Weatherable.Kind.None
                    ? default(Amounts)
                    : WeatheringModel.Edited(building, place, table.facts, WeatheringModel.AmountsFor(building, place, table.facts, table.epochTick));
                amounts.soot = 0;
            }
            finally
            {
                working = false;
            }
            Computed++;
            table.placed[key] = amounts;
            return amounts;
        }

        private static Amounts Elsewhere(Map map, int id)
        {
            Table table;
            Amounts amounts = default(Amounts);
            if (!tables.TryGetValue(map, out table)) return amounts;
            lock (gate) table.amounts.TryGetValue(id, out amounts);
            return amounts;
        }

        internal static void Forget(Building building)
        {
            Map map = building != null ? building.Map : null;
            if (map == null) return;
            Table table;
            if (!tables.TryGetValue(map, out table)) return;
            lock (gate) table.amounts.Remove(building.thingIDNumber);
            for (int p = 0; p < Places.Count; p++) table.placed.Remove(Places.Key(building.thingIDNumber, (Place)p));
        }

        internal static int EpochNow()
        {
            TickManager ticks = Find.TickManager;
            return Schedule.Epoch(ticks != null ? ticks.TicksGame : 0, Schedule.PeriodTicks(Tuning.Current.updateDays));
        }
    }
}
