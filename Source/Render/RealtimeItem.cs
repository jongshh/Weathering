using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Sources;

namespace Weathering.Render
{
    internal struct RealtimeItem
    {
        public Building thing;
        public Building_Door door;
        public bool panels;
        public DrawnPlane plane;
        public Material material;
        public Amounts amounts;
        public Amounts other;
        public int sides;
        public float slide;
        public float panelWidth;
        public bool upper;
        public bool top;
        public TurretTopPlane turret;
        public bool moving;
        public MovingPlane free;
        public int index;
        public int group;
    }

    internal static class PlaneShapes
    {
        internal sealed class Plane
        {
            public Vector3[] verts;
            public Vector2[] uvs;
            public int[] tris;
        }

        internal static readonly float[] Rows = { -0.5f, -0.2f, 0.2f, 0.5f };

        private static readonly Dictionary<Mesh, Plane> planes = new Dictionary<Mesh, Plane>();

        internal static Plane Of(Mesh mesh)
        {
            if (mesh == null) return null;
            Plane plane;
            if (planes.TryGetValue(mesh, out plane)) return plane;
            Vector3[] verts = mesh.vertices;
            Vector2[] uvs = mesh.uv;
            int[] tris = mesh.triangles;
            if (verts != null && uvs != null && tris != null && verts.Length == 4 && uvs.Length == 4 && tris.Length == 6)
                plane = new Plane { verts = verts, uvs = uvs, tris = tris };
            planes[mesh] = plane;
            return plane;
        }

        internal static ulong Step(ulong hash, uint value)
        {
            return (hash ^ value) * 1099511628211UL;
        }
    }
}
