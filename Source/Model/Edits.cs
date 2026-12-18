using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Verse;
using Weathering.Core;

namespace Weathering.Model
{
    internal static class Edits
    {
        private sealed class OfMap
        {
            public readonly Dictionary<int, Edit> things = new Dictionary<int, Edit>();
            public readonly Dictionary<int, Edit> cells = new Dictionary<int, Edit>();
        }

        private static readonly ConditionalWeakTable<Map, OfMap> maps = new ConditionalWeakTable<Map, OfMap>();
        private static Map lastMap;
        private static OfMap last;
        private static int held;

        internal static int Serial;

        internal static bool None { get { return held == 0; } }

        private static OfMap Of(Map map, bool make)
        {
            if (ReferenceEquals(map, lastMap)) return last;
            OfMap found;
            if (!maps.TryGetValue(map, out found))
            {
                if (!make) return null;
                found = maps.GetOrCreateValue(map);
            }
            lastMap = map;
            last = found;
            return found;
        }

        internal static Edit OfThing(Map map, int id)
        {
            if (held == 0 || map == null) return null;
            OfMap of = Of(map, false);
            Edit edit;
            return of != null && of.things.TryGetValue(id, out edit) ? edit : null;
        }

        internal static Edit OfCell(Map map, IntVec3 cell)
        {
            if (held == 0 || map == null || !cell.InBounds(map)) return null;
            OfMap of = Of(map, false);
            Edit edit;
            return of != null && of.cells.TryGetValue(map.cellIndices.CellToIndex(cell), out edit) ? edit : null;
        }

        internal static Edit ThingToChange(Map map, int id)
        {
            OfMap of = Of(map, true);
            Edit edit;
            if (!of.things.TryGetValue(id, out edit))
            {
                edit = new Edit();
                of.things[id] = edit;
                held++;
            }
            return edit;
        }

        internal static Edit CellToChange(Map map, IntVec3 cell)
        {
            OfMap of = Of(map, true);
            int index = map.cellIndices.CellToIndex(cell);
            Edit edit;
            if (!of.cells.TryGetValue(index, out edit))
            {
                edit = new Edit();
                of.cells[index] = edit;
                held++;
            }
            return edit;
        }

        internal static void DoneThing(Map map, int id)
        {
            Serial++;
            OfMap of = Of(map, false);
            Edit edit;
            if (of != null && of.things.TryGetValue(id, out edit) && edit.Untouched)
            {
                of.things.Remove(id);
                held--;
            }
        }

        internal static void DoneCell(Map map, IntVec3 cell)
        {
            Serial++;
            OfMap of = Of(map, false);
            int index = map.cellIndices.CellToIndex(cell);
            Edit edit;
            if (of != null && of.cells.TryGetValue(index, out edit) && edit.Untouched)
            {
                of.cells.Remove(index);
                held--;
            }
        }

        internal static void ForgetThing(Map map, int id)
        {
            if (held == 0 || map == null) return;
            OfMap of = Of(map, false);
            if (of != null && of.things.Remove(id))
            {
                held--;
                Serial++;
            }
        }

        internal static void ForgetCell(Map map, IntVec3 cell)
        {
            if (held == 0 || map == null || !cell.InBounds(map)) return;
            OfMap of = Of(map, false);
            if (of != null && of.cells.Remove(map.cellIndices.CellToIndex(cell)))
            {
                held--;
                Serial++;
            }
        }

        internal static void MapGone(Map map)
        {
            Clear(map);
            if (ReferenceEquals(map, lastMap))
            {
                lastMap = null;
                last = null;
            }
        }

        internal static int Clear(Map map)
        {
            if (map == null) return 0;
            OfMap of = Of(map, false);
            if (of == null) return 0;
            int count = of.things.Count + of.cells.Count;
            held -= count;
            if (held < 0) held = 0;
            of.things.Clear();
            of.cells.Clear();
            Serial++;
            return count;
        }

        internal static void ClearCells(Map map)
        {
            if (held == 0 || map == null) return;
            OfMap of = Of(map, false);
            if (of == null || of.cells.Count == 0) return;
            held -= of.cells.Count;
            if (held < 0) held = 0;
            of.cells.Clear();
            Serial++;
        }

        internal static int CountOf(Map map, out int things, out int cells)
        {
            things = cells = 0;
            OfMap of = map != null ? Of(map, false) : null;
            if (of == null) return 0;
            things = of.things.Count;
            cells = of.cells.Count;
            return things + cells;
        }
    }
}
