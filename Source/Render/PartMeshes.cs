using System.Collections.Generic;
using UnityEngine;

namespace Weathering.Render
{
    internal static class PartMeshes
    {
        private sealed class Entry
        {
            public Mesh mesh;
            public int usedFrame;
            public int count;
        }

        private const int ReuseFrom = 768;
        private const int PerFrame = 12;
        private static int madeFrame = -1;
        private static int madeInFrame;
        private const int IdleFrames = 600;
        private const int ScanEvery = 30;
        private const int ScanFor = 64;

        private static readonly Dictionary<ulong, Entry> entries = new Dictionary<ulong, Entry>();
        private static readonly List<ulong> idle = new List<ulong>();
        private static int idleCount;
        private static int scannedFrame = int.MinValue / 2;
        private static bool foundMany;

        internal static int Made;
        internal static int Reused;

        internal static int Count
        {
            get { return entries.Count; }
        }

        internal static bool TryGet(ulong key, int frame, out Mesh mesh)
        {
            Entry entry;
            if (entries.TryGetValue(key, out entry) && entry.mesh != null)
            {
                entry.usedFrame = frame;
                mesh = entry.mesh;
                return true;
            }
            mesh = null;
            return false;
        }

        internal static bool MayMake(int frame)
        {
            if (frame != madeFrame)
            {
                madeFrame = frame;
                madeInFrame = 0;
            }
            return madeInFrame < PerFrame;
        }

        internal static Mesh Add(ulong key, int frame, Vector3[] verts, Vector3[] uvs, Color32[] colors, int[] tris)
        {
            madeInFrame++;
            Mesh mesh = entries.Count >= ReuseFrom ? TakeIdle(frame, verts.Length) : null;
            if (mesh == null)
            {
                mesh = new Mesh();
                Made++;
            }
            else
            {
                mesh.Clear();
                Reused++;
            }
            mesh.vertices = verts;
            mesh.SetUVs(0, uvs);
            mesh.colors32 = colors;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(3f, 3f, 3f));
            entries[key] = new Entry { mesh = mesh, usedFrame = frame, count = verts.Length };
            return mesh;
        }

        private static Mesh TakeIdle(int frame, int count)
        {
            if (idleCount != count) idle.Clear();
            if (idle.Count == 0 && (foundMany || frame < scannedFrame || frame - scannedFrame >= ScanEvery || idleCount != count))
            {
                scannedFrame = frame;
                idleCount = count;
                foreach (KeyValuePair<ulong, Entry> pair in entries)
                {
                    Entry entry = pair.Value;
                    if (entry.count != count || entry.mesh == null) continue;
                    if (frame >= entry.usedFrame && frame - entry.usedFrame <= IdleFrames) continue;
                    idle.Add(pair.Key);
                    if (idle.Count >= ScanFor) break;
                }
                foundMany = idle.Count >= ScanFor;
            }
            for (int i = idle.Count - 1; i >= 0; i--)
            {
                ulong key = idle[i];
                idle.RemoveAt(i);
                Entry entry;
                if (!entries.TryGetValue(key, out entry) || entry.mesh == null) continue;
                if (frame >= entry.usedFrame && frame - entry.usedFrame <= IdleFrames) continue;
                entries.Remove(key);
                return entry.mesh;
            }
            return null;
        }
    }
}
