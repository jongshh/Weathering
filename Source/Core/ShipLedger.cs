using System.Collections.Generic;

namespace Weathering.Core
{
    internal sealed class ShipLedger
    {
        internal const int None = int.MinValue;
        internal const int Ancient = -1000000000;

        private readonly Dictionary<int, int> origin = new Dictionary<int, int>();
        private readonly Dictionary<int, int> landed = new Dictionary<int, int>();

        internal int Count
        {
            get { return origin.Count; }
        }

        internal void Set(int id, int originTick, int landedTick)
        {
            origin[id] = originTick;
            landed[id] = landedTick;
        }

        internal int OriginOf(int id, int spawnedTick)
        {
            int tick;
            if (!origin.TryGetValue(id, out tick)) return None;
            if (spawnedTick < 0) return tick;
            int at;
            return landed.TryGetValue(id, out at) && at == spawnedTick ? tick : None;
        }

        internal int LandedOf(int id, int spawnedTick)
        {
            int at;
            if (!origin.ContainsKey(id) || !landed.TryGetValue(id, out at)) return None;
            return spawnedTick < 0 || at == spawnedTick ? at : None;
        }

        internal static bool IsAncient(int originTick)
        {
            return originTick != None && originTick <= Ancient / 2;
        }

        internal void ToSave(ICollection<int> alive, out Dictionary<int, int> origins, out Dictionary<int, int> landings)
        {
            origins = new Dictionary<int, int>();
            landings = new Dictionary<int, int>();
            foreach (KeyValuePair<int, int> pair in origin)
            {
                if (alive != null && !alive.Contains(pair.Key)) continue;
                origins[pair.Key] = pair.Value;
                int at;
                landings[pair.Key] = landed.TryGetValue(pair.Key, out at) ? at : -1;
            }
        }

        internal void Replace(Dictionary<int, int> origins, Dictionary<int, int> landings)
        {
            origin.Clear();
            landed.Clear();
            if (origins == null) return;
            foreach (KeyValuePair<int, int> pair in origins)
            {
                origin[pair.Key] = pair.Value;
                int at;
                landed[pair.Key] = landings != null && landings.TryGetValue(pair.Key, out at) ? at : -1;
            }
        }
    }
}
