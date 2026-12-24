using System;
using System.Collections.Generic;

namespace Weathering.Core
{
    internal static class CellStates
    {
        internal const byte Covered = 4;
        internal const byte SoilHoled = 5, IndoorHoled = 6;
        internal const byte Unknown = 255;

        internal static bool IsPlace(byte state)
        {
            return state < Places.Count || Holed(state);
        }

        internal static bool Holed(byte state)
        {
            return state == SoilHoled || state == IndoorHoled;
        }

        internal static Place PlaceOf(byte state)
        {
            return state == SoilHoled ? Place.IndoorSoil : state == IndoorHoled ? Place.Indoor : (Place)state;
        }

        internal static byte Of(Place place, bool holed)
        {
            if (!holed || Places.Outdoors(place)) return (byte)place;
            return place == Place.IndoorSoil ? SoilHoled : IndoorHoled;
        }
    }

    internal struct PlacePast
    {
        internal const int Most = 3;

        public int count;
        public int tick0, tick1, tick2;
        public byte before0, before1, before2;
        public bool holed;

        internal int TickAt(int i)
        {
            return i == 0 ? tick0 : i == 1 ? tick1 : tick2;
        }

        internal byte BeforeAt(int i)
        {
            return i == 0 ? before0 : i == 1 ? before1 : before2;
        }

        internal void Put(int i, int tick, byte before)
        {
            if (i == 0)
            {
                tick0 = tick;
                before0 = before;
            }
            else if (i == 1)
            {
                tick1 = tick;
                before1 = before;
            }
            else
            {
                tick2 = tick;
                before2 = before;
            }
        }

        internal bool Same(PlacePast other)
        {
            if (count != other.count || holed != other.holed) return false;
            for (int i = 0; i < count; i++)
                if (TickAt(i) != other.TickAt(i) || BeforeAt(i) != other.BeforeAt(i)) return false;
            return true;
        }

        internal PlacePast Shifted(long by, long until, long by2, long until2)
        {
            PlacePast past = this;
            for (int i = 0; i < count; i++)
            {
                long tick = TickAt(i);
                long moved = tick;
                if (tick <= until) moved -= by;
                if (tick <= until2) moved -= by2;
                tick = moved;
                past.Put(i, tick < int.MinValue ? int.MinValue : tick > int.MaxValue ? int.MaxValue : (int)tick, BeforeAt(i));
            }
            return past;
        }

        internal int Hash()
        {
            unchecked
            {
                int hash = holed ? count + 16 : count;
                for (int i = 0; i < count; i++) hash = (hash * 31 + TickAt(i)) * 7 + BeforeAt(i);
                return hash;
            }
        }

        internal static PlacePast Noted(PlacePast past, int tick, byte before, byte now)
        {
            if (before == now) return past;
            if (past.count > 0)
            {
                int last = past.count - 1;
                int lastTick = past.TickAt(last);
                if ((long)tick - lastTick <= PastRule.MergeTicks)
                {
                    if (past.BeforeAt(last) == now) past.count--;
                    else past.Put(last, tick > lastTick ? tick : lastTick, past.BeforeAt(last));
                    return past;
                }
            }
            if (past.count < Most)
            {
                past.Put(past.count, tick, before);
                past.count++;
                return past;
            }
            long first = (long)past.tick1 - past.tick0, second = (long)past.tick2 - past.tick1, third = (long)tick - past.tick2;
            if (first <= second && first <= third)
            {
                if (past.before0 == past.before2)
                {
                    past.Put(0, past.tick2, past.before2);
                    past.Put(1, tick, before);
                    past.count = 2;
                }
                else
                {
                    past.Put(0, past.tick1, past.before0);
                    past.Put(1, past.tick2, past.before2);
                    past.Put(2, tick, before);
                }
            }
            else if (second <= third)
            {
                if (past.before1 == before)
                {
                    past.Put(1, tick, before);
                    past.count = 2;
                }
                else
                {
                    past.Put(1, past.tick2, past.before1);
                    past.Put(2, tick, before);
                }
            }
            else if (past.before2 == now) past.count = 2;
            else past.Put(2, tick, past.before2);
            return past;
        }
    }

    internal static class PastRule
    {
        internal const int MergeTicks = 2500;
        internal const int SettleTicks = Schedule.TicksPerDay;
        internal const int LookEveryTicks = Schedule.TicksPerDay;
        internal const double LookBudgetMs = 0.05;
    }

    internal sealed class PlacePasts
    {
        private const byte Version = 1;

        private readonly Dictionary<int, PlacePast> cells = new Dictionary<int, PlacePast>();
        private byte[] seen;

        internal bool Unsettled = true;

        internal int Count
        {
            get { return cells.Count; }
        }

        internal void Size(int size)
        {
            if (seen != null && seen.Length == size) return;
            seen = new byte[size];
            for (int i = 0; i < size; i++) seen[i] = CellStates.Unknown;
        }

        internal void Unlearn()
        {
            if (seen == null) return;
            for (int i = 0; i < seen.Length; i++) seen[i] = CellStates.Unknown;
            Unsettled = true;
        }

        internal void Look(int index, byte state, int tick)
        {
            if (seen == null || index < 0 || index >= seen.Length) return;
            byte was = seen[index];
            if (was == state) return;
            seen[index] = state;
            if (was != CellStates.Unknown) Note(index, tick, was, state);
        }

        internal byte Seen(int index)
        {
            return seen != null && index >= 0 && index < seen.Length ? seen[index] : CellStates.Unknown;
        }

        internal PlacePast Of(int index)
        {
            PlacePast past;
            return cells.Count > 0 && cells.TryGetValue(index, out past) ? past : default(PlacePast);
        }

        internal void Note(int index, int tick, byte before, byte now)
        {
            if (index < 0 || before == now || !CellStates.IsPlace(now) && now != CellStates.Covered) return;
            if (!CellStates.IsPlace(before) && before != CellStates.Covered) return;
            PlacePast past = PlacePast.Noted(Of(index), tick, before, now);
            if (past.count == 0) cells.Remove(index);
            else cells[index] = past;
        }

        internal void Put(int index, PlacePast past)
        {
            if (index < 0) return;
            past.holed = false;
            if (past.count <= 0) cells.Remove(index);
            else cells[index] = past;
        }

        internal void Clear()
        {
            cells.Clear();
        }

        internal byte[] ToBytes()
        {
            if (cells.Count == 0) return null;
            var bytes = new List<byte>(5 + cells.Count * 12);
            bytes.Add(Version);
            Int(bytes, cells.Count);
            foreach (KeyValuePair<int, PlacePast> pair in cells)
            {
                PlacePast past = pair.Value;
                Int(bytes, pair.Key);
                bytes.Add((byte)past.count);
                for (int i = 0; i < past.count; i++)
                {
                    Int(bytes, past.TickAt(i));
                    bytes.Add(past.BeforeAt(i));
                }
            }
            return bytes.ToArray();
        }

        internal bool FromBytes(byte[] bytes, int size)
        {
            Clear();
            if (bytes == null) return true;
            if (bytes.Length < 5 || bytes[0] != Version) return false;
            int at = 1;
            int count = ReadInt(bytes, ref at);
            if (count < 0) return false;
            for (int c = 0; c < count; c++)
            {
                if (at + 5 > bytes.Length) return Fail();
                int index = ReadInt(bytes, ref at);
                int n = bytes[at++];
                if (index < 0 || index >= size || n < 1 || n > PlacePast.Most || at + n * 5 > bytes.Length) return Fail();
                var past = default(PlacePast);
                for (int i = 0; i < n; i++)
                {
                    int tick = ReadInt(bytes, ref at);
                    byte before = bytes[at++];
                    if (!CellStates.IsPlace(before) && before != CellStates.Covered) return Fail();
                    if (i == 0)
                    {
                        past.tick0 = tick;
                        past.before0 = before;
                    }
                    else if (i == 1)
                    {
                        past.tick1 = tick;
                        past.before1 = before;
                    }
                    else
                    {
                        past.tick2 = tick;
                        past.before2 = before;
                    }
                }
                past.count = n;
                cells[index] = past;
            }
            return at == bytes.Length || Fail();
        }

        private bool Fail()
        {
            Clear();
            return false;
        }

        private static void Int(List<byte> bytes, int value)
        {
            bytes.Add((byte)value);
            bytes.Add((byte)(value >> 8));
            bytes.Add((byte)(value >> 16));
            bytes.Add((byte)(value >> 24));
        }

        private static int ReadInt(byte[] bytes, ref int at)
        {
            int value = bytes[at] | (bytes[at + 1] << 8) | (bytes[at + 2] << 16) | (bytes[at + 3] << 24);
            at += 4;
            return value;
        }
    }
}
