using System.Collections.Generic;

namespace Weathering.Core
{
    internal sealed class CleanLedger
    {
        private readonly Dictionary<int, int> restoredAt = new Dictionary<int, int>();

        internal int Count
        {
            get { return restoredAt.Count; }
        }

        internal void Set(int id, int tick)
        {
            int was;
            if (!restoredAt.TryGetValue(id, out was) || tick > was) restoredAt[id] = tick;
        }

        internal void Remove(int id)
        {
            restoredAt.Remove(id);
        }

        internal bool Has(int id)
        {
            return restoredAt.ContainsKey(id);
        }

        internal int TickOf(int id)
        {
            int tick;
            return restoredAt.TryGetValue(id, out tick) ? tick : -1;
        }

        internal static int Later(int spawnTick, int restoredTick)
        {
            return restoredTick >= 0 && restoredTick > spawnTick ? restoredTick : spawnTick;
        }

        internal static bool CountsFromRestore(int tick, int restoredTick)
        {
            return restoredTick >= 0 && restoredTick >= tick;
        }

        internal int From(int id, int spawnTick)
        {
            int tick;
            return restoredAt.TryGetValue(id, out tick) && tick > spawnTick ? tick : spawnTick;
        }

        internal Dictionary<int, int> ToSave(ICollection<int> alive)
        {
            var kept = new Dictionary<int, int>();
            foreach (KeyValuePair<int, int> pair in restoredAt)
                if (alive == null || alive.Contains(pair.Key)) kept[pair.Key] = pair.Value;
            return kept;
        }

        internal void Replace(Dictionary<int, int> loaded)
        {
            restoredAt.Clear();
            if (loaded == null) return;
            foreach (KeyValuePair<int, int> pair in loaded) restoredAt[pair.Key] = pair.Value;
        }
    }
}
