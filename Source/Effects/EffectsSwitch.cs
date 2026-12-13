using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Weathering.Core;

namespace Weathering.Effects
{
    internal static class EffectsSwitch
    {
        internal const int Bench = 0, Door = 1, Beauty = 2, Clean = 3, Kinds = 4;

        internal static readonly List<KeyValuePair<StatDef, StatPart_Weathering>> Hung = new List<KeyValuePair<StatDef, StatPart_Weathering>>();
        private static readonly List<StatDef> loosened = new List<StatDef>();

        internal static void Attach()
        {
            try
            {
                if (EffectTuning.bench) Hang("WorkTableWorkSpeedFactor", () => new StatPart_WeatheringBench());
                if (EffectTuning.door) Hang("DoorOpenSpeed", () => new StatPart_WeatheringDoor());
                if (EffectTuning.beauty)
                {
                    Hang("Beauty", () => new StatPart_WeatheringBeauty());
                    Hang("BeautyOutdoors", () => new StatPart_WeatheringBeauty());
                }
                if (EffectTuning.clean) Hang("Cleanliness", () => new StatPart_WeatheringClean());
            }
            catch (Exception e)
            {
                Log.Error("[Weathering] The effects could not be set up. Stats stay as the game has them: " + e);
            }
        }

        private static void Hang(string statName, Func<StatPart_Weathering> make)
        {
            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(statName);
            if (stat == null) return;
            for (int i = 0; i < Hung.Count; i++)
                if (Hung[i].Key == stat) return;
            StatPart_Weathering part = make();
            part.parentStat = stat;
            if (stat.parts == null) stat.parts = new List<StatPart>();
            stat.parts.Add(part);
            if (stat.immutable)
            {
                stat.immutable = false;
                stat.Worker.SetCacheability(false);
                loosened.Add(stat);
            }
            Hung.Add(new KeyValuePair<StatDef, StatPart_Weathering>(stat, part));
        }

        internal static void Detach()
        {
            for (int i = 0; i < Hung.Count; i++)
                if (Hung[i].Key.parts != null) Hung[i].Key.parts.Remove(Hung[i].Value);
            Hung.Clear();
            for (int i = 0; i < loosened.Count; i++)
            {
                loosened[i].immutable = true;
                loosened[i].Worker.SetCacheability(true);
            }
            loosened.Clear();
        }

        private struct Seen
        {
            public int epoch, version;
            public float beauty, clean;
        }

        private static readonly Dictionary<int, Seen> seenBy = new Dictionary<int, Seen>();

        internal static void Frame(Map map)
        {
            if (!EffectTuning.Rooms || Hung.Count == 0 || map == null) return;
            var now = new Seen { epoch = AmountTable.EpochNow(), version = Tuning.Version, beauty = EffectTuning.beautyStrength, clean = EffectTuning.cleanStrength };
            Seen seen;
            bool known = seenBy.TryGetValue(map.uniqueID, out seen);
            if (known && seen.epoch == now.epoch && seen.version == now.version && seen.beauty == now.beauty && seen.clean == now.clean) return;
            seenBy[map.uniqueID] = now;
            if (!known) return;
            Recount(map);
        }

        internal static void Restored(Building building)
        {
            if (!EffectTuning.Rooms || Hung.Count == 0 || building == null) return;
            Map map = building.Map;
            if (map == null) return;
            try
            {
                CellRect around = building.OccupiedRect().ExpandedBy(1);
                for (int z = around.minZ; z <= around.maxZ; z++)
                    for (int x = around.minX; x <= around.maxX; x++)
                    {
                        var cell = new IntVec3(x, 0, z);
                        if (!cell.InBounds(map)) continue;
                        Room room = cell.GetRoom(map);
                        if (room != null) room.Notify_BedTypeChanged();
                    }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] The rooms around a restored building could not be told to count their stats again: " + e, 0x57580511);
            }
        }

        internal static void Recount(Map map)
        {
            try
            {
                IReadOnlyList<Room> rooms = map.regionGrid.AllRooms;
                for (int i = 0; i < rooms.Count; i++) rooms[i].Notify_BedTypeChanged();
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] The rooms could not be told to count their stats again: " + e, 0x57580510);
            }
        }
    }
}
