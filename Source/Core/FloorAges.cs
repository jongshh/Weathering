using System;

namespace Weathering.Core
{
    internal sealed class FloorAges
    {
        private int[] ticks;
        private int count;

        internal int Count
        {
            get { return count; }
        }

        internal int TickOf(int index)
        {
            int[] held = ticks;
            return held != null && index >= 0 && index < held.Length ? held[index] : -1;
        }

        internal void Set(int index, int tick, int size)
        {
            if (tick < 0 || index < 0 || index >= size) return;
            int was = TickOf(index);
            if (was >= tick) return;
            Put(index, tick, size);
        }

        internal void Put(int index, int tick, int size)
        {
            if (index < 0 || index >= size) return;
            if (ticks == null || ticks.Length != size)
            {
                if (tick < 0) return;
                Grow(size);
            }
            int was = ticks[index];
            if (tick < 0) tick = -1;
            if (was < 0 && tick >= 0) count++;
            else if (was >= 0 && tick < 0) count--;
            ticks[index] = tick;
        }

        private void Grow(int size)
        {
            var made = new int[size];
            for (int i = 0; i < size; i++) made[i] = -1;
            int[] held = ticks;
            if (held != null)
                for (int i = 0; i < held.Length && i < size; i++) made[i] = held[i];
            ticks = made;
            count = 0;
            for (int i = 0; i < size; i++)
                if (made[i] >= 0) count++;
        }

        internal void Clear()
        {
            ticks = null;
            count = 0;
        }

        internal byte[] ToBytes(Func<int, bool> keep)
        {
            int[] held = ticks;
            if (held == null || count == 0) return null;
            byte[] bytes = null;
            for (int i = 0; i < held.Length; i++)
            {
                int tick = held[i];
                if (tick < 0 || (keep != null && !keep(i))) continue;
                if (bytes == null)
                {
                    bytes = new byte[held.Length * 4];
                    for (int j = 0; j < bytes.Length; j++) bytes[j] = 0xFF;
                }
                int at = i * 4;
                bytes[at] = (byte)tick;
                bytes[at + 1] = (byte)(tick >> 8);
                bytes[at + 2] = (byte)(tick >> 16);
                bytes[at + 3] = (byte)(tick >> 24);
            }
            return bytes;
        }

        internal bool FromBytes(byte[] bytes, int size)
        {
            Clear();
            if (bytes == null) return true;
            if (size <= 0 || bytes.Length != size * 4) return false;
            var made = new int[size];
            int kept = 0;
            for (int i = 0; i < size; i++)
            {
                int at = i * 4;
                int tick = bytes[at] | (bytes[at + 1] << 8) | (bytes[at + 2] << 16) | (bytes[at + 3] << 24);
                if (tick < 0) tick = -1;
                else kept++;
                made[i] = tick;
            }
            if (kept == 0) return true;
            ticks = made;
            count = kept;
            return true;
        }
    }
}
