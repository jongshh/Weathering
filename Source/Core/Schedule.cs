using System;
using System.Collections.Generic;

namespace Weathering.Core
{
    internal static class Schedule
    {
        internal const int TicksPerDay = 60000;

        internal static readonly int[] DayChoices = { 3, 7, 15, 30, 60 };

        internal static int PeriodTicks(float days)
        {
            if (!(days >= 1f)) days = 1f;
            if (days > 600f) days = 600f;
            return (int)(days * TicksPerDay + 0.5f);
        }

        internal static int Epoch(int ticksGame, int periodTicks)
        {
            if (ticksGame < 0) ticksGame = 0;
            return ticksGame / Math.Max(1, periodTicks);
        }

        internal static int EpochTick(int epoch, int periodTicks)
        {
            return epoch * Math.Max(1, periodTicks);
        }

        internal static float AgeDays(int atTick, int spawnTick)
        {
            long age = (long)atTick - spawnTick;
            return age > 0 ? age / (float)TicksPerDay : 0f;
        }
    }

    internal sealed class EpochMemory
    {
        internal const float WearToBare = 0.5f;

        private struct Shown
        {
            public Amounts amounts;
            public int sides;
            public float health;
        }

        private readonly Dictionary<int, Shown> shown = new Dictionary<int, Shown>();
        private readonly HashSet<int> burned = new HashSet<int>();
        private int epoch = int.MinValue;
        private long stamp = long.MinValue;

        internal int Count { get { return shown.Count; } }

        internal Amounts Settle(int id, int epoch, long stamp, Amounts fresh, int freshSides, float health, out int sides)
        {
            Enter(epoch, stamp);
            Shown before;
            float startHealth = health;
            if (shown.TryGetValue(id, out before))
            {
                startHealth = before.health;
                float lost = startHealth - health;
                if (lost > 0f)
                {
                    float kept = lost >= WearToBare ? 0f : 1f - lost / WearToBare;
                    fresh.moss = (byte)(fresh.moss * kept + 0.5f);
                    fresh.rust = (byte)(fresh.rust * kept + 0.5f);
                    fresh.dust = (byte)(fresh.dust * kept + 0.5f);
                    fresh.ivy = (byte)(fresh.ivy * kept + 0.5f);
                }
                if (before.amounts.moss < fresh.moss) fresh.moss = before.amounts.moss;
                if (before.amounts.grime < fresh.grime) fresh.grime = before.amounts.grime;
                if (before.amounts.rust < fresh.rust) fresh.rust = before.amounts.rust;
                if (before.amounts.dust < fresh.dust) fresh.dust = before.amounts.dust;
                if (before.amounts.ivy < fresh.ivy) fresh.ivy = before.amounts.ivy;
                freshSides &= before.sides;
            }
            shown[id] = new Shown { amounts = fresh, sides = freshSides, health = startHealth };
            sides = freshSides;
            return fresh;
        }

        internal bool NoteBurning(int id, int epoch, long stamp, bool burning)
        {
            Enter(epoch, stamp);
            if (burning) burned.Add(id);
            return burning || burned.Contains(id);
        }

        private void Enter(int epoch, long stamp)
        {
            if (epoch == this.epoch && stamp == this.stamp) return;
            shown.Clear();
            burned.Clear();
            this.epoch = epoch;
            this.stamp = stamp;
        }

        internal void Forget(int id)
        {
            shown.Remove(id);
        }

        internal bool TryPeek(int id, out Amounts amounts, out int sides)
        {
            Shown value;
            bool found = shown.TryGetValue(id, out value);
            amounts = value.amounts;
            sides = value.sides;
            return found;
        }

        internal void Clear()
        {
            shown.Clear();
            burned.Clear();
            epoch = int.MinValue;
            stamp = long.MinValue;
        }
    }

    internal sealed class CreationIndex
    {
        private readonly int[] ids;
        private readonly int[] earliestFrom;
        private readonly int lowId, lowTick, highId, highTick;

        internal CreationIndex(int[] knownIds, int[] knownTicks, int count, int lowId, int lowTick, int highId, int highTick)
        {
            ids = new int[count];
            var ticks = new int[count];
            Array.Copy(knownIds, ids, count);
            Array.Copy(knownTicks, ticks, count);
            Array.Sort(ids, ticks);
            earliestFrom = new int[count];
            int earliest = int.MaxValue;
            for (int i = count - 1; i >= 0; i--)
            {
                if (ticks[i] < earliest) earliest = ticks[i];
                earliestFrom[i] = earliest;
            }
            this.lowId = lowId;
            this.lowTick = lowTick;
            this.highId = highId;
            this.highTick = highTick;
        }

        internal int Estimate(int id)
        {
            int low = 0, high = ids.Length;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (ids[middle] > id) high = middle; else low = middle + 1;
            }
            int upperId = low < ids.Length ? ids[low] : highId;
            int upperTick = low < ids.Length ? earliestFrom[low] : highTick;
            if (upperTick < lowTick) upperTick = lowTick;
            if (id <= lowId || upperId <= lowId) return lowTick;
            if (id >= upperId) return upperTick;
            return lowTick + (int)((long)(upperTick - lowTick) * (id - lowId) / (upperId - lowId));
        }
    }
}
