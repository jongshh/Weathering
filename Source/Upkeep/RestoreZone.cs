using UnityEngine;
using Verse;

namespace Weathering.Upkeep
{
    internal sealed class RestoreZone : ICellBoolGiver
    {
        private const string Label = "restoreZone";
        private const int Queue = 3650;
        private const float Opacity = 0.33f;
        private static readonly Color Tint = new Color(0.30f, 0.78f, 0.70f);

        private readonly Map map;
        private bool[] cells;
        private int count;
        private CellBoolDrawer drawer;
        private bool wanted;
        private int drawnFrame = -1;
        internal static long Drawn;

        internal bool HasDrawer
        {
            get { return drawer != null; }
        }

        internal RestoreZone(Map map)
        {
            this.map = map;
        }

        internal int Count
        {
            get { return count; }
        }

        internal bool Has(IntVec3 cell)
        {
            return cells != null && cell.InBounds(map) && cells[map.cellIndices.CellToIndex(cell)];
        }

        internal void Set(IntVec3 cell, bool value)
        {
            if (!cell.InBounds(map)) return;
            int index = map.cellIndices.CellToIndex(cell);
            if (cells == null)
            {
                if (!value) return;
                cells = new bool[map.cellIndices.NumGridCells];
            }
            if (cells[index] == value) return;
            cells[index] = value;
            count += value ? 1 : -1;
            if (drawer != null) drawer.SetDirty();
        }

        public Color Color
        {
            get { return Tint; }
        }

        public bool GetCellBool(int index)
        {
            return cells != null && cells[index];
        }

        public Color GetCellExtraColor(int index)
        {
            return Color.white;
        }

        internal void MarkForDraw()
        {
            if (map != Find.CurrentMap || Find.ScreenshotModeHandler.Active) return;
            wanted = true;
        }

        internal void Update()
        {
            if (!wanted) return;
            wanted = false;
            Draw();
        }

        internal void DrawNow()
        {
            if (count <= 0 || Find.ScreenshotModeHandler.Active) return;
            Draw();
        }

        private void Draw()
        {
            int frame = Time.frameCount;
            if (drawnFrame == frame) return;
            drawnFrame = frame;
            if (drawer == null) drawer = new CellBoolDrawer(this, map.Size.x, map.Size.z, Queue, Opacity);
            drawer.MarkForDraw();
            drawer.CellBoolDrawerUpdate();
            Drawn++;
        }

        internal void ExposeData()
        {
            int size = map.cellIndices.NumGridCells;
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                if (cells == null || count <= 0) return;
                DataExposeUtility.LookBoolArray(ref cells, size, Label);
            }
            else if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                var read = new bool[size];
                DataExposeUtility.LookBoolArray(ref read, size, Label);
                int set = 0;
                if (read != null && read.Length == size)
                    for (int i = 0; i < size; i++)
                        if (read[i]) set++;
                cells = set > 0 ? read : null;
                count = set;
                if (drawer != null) drawer.SetDirty();
            }
        }
    }
}
