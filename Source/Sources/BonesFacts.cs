using System;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace Weathering.Sources
{
    internal static class BonesFacts
    {
        internal struct Plane
        {
            public Mesh mesh;
            public Matrix4x4 matrix;
            public Material main;
        }

        private static bool bound, usable;
        private static MethodInfo flagsNow, bodyPos, drawParms;
        private static readonly object[] posArgs = new object[3];
        private static readonly object[] parmArgs = new object[5];

        private static bool Bind()
        {
            if (bound) return usable;
            bound = true;
            try
            {
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                PropertyInfo flags = typeof(PawnRenderer).GetProperty("DefaultRenderFlagsNow", any);
                flagsNow = flags != null ? flags.GetGetMethod(true) : null;
                bodyPos = typeof(PawnRenderer).GetMethod("GetBodyPos", any, null, new[] { typeof(Vector3), typeof(PawnPosture), typeof(bool).MakeByRefType() }, null);
                drawParms = typeof(PawnRenderer).GetMethod("GetDrawParms", any, null,
                    new[] { typeof(Vector3), typeof(float), typeof(Rot4), typeof(RotDrawMode), typeof(PawnRenderFlags) }, null);
                usable = flagsNow != null && flagsNow.ReturnType == typeof(PawnRenderFlags)
                    && bodyPos != null && bodyPos.ReturnType == typeof(Vector3)
                    && drawParms != null && drawParms.ReturnType == typeof(PawnDrawParms);
                if (!usable) Log.Error("[Weathering] The game's pawn renderer is not what it was (flags, body position or draw parameters). Corpses get no weathering.");
            }
            catch (Exception e)
            {
                usable = false;
                Log.Error("[Weathering] Reading the game's pawn renderer failed. Corpses get no weathering: " + e);
            }
            return usable;
        }

        internal static bool IsBones(Corpse corpse)
        {
            return corpse != null && corpse.Spawned && !corpse.Bugged && corpse.CurRotDrawMode == RotDrawMode.Dessicated;
        }

        internal static int Clothes(Corpse corpse)
        {
            Pawn pawn = corpse.InnerPawn;
            return pawn != null && pawn.apparel != null ? pawn.apparel.WornApparelCount : 0;
        }

        internal static int Planes(Corpse corpse, Plane[] into, out float top)
        {
            top = 0f;
            Pawn pawn = corpse.InnerPawn;
            if (pawn == null || pawn.Drawer == null || !Bind()) return 0;
            PawnRenderer renderer = pawn.Drawer.renderer;
            PawnRenderTree tree = renderer != null ? renderer.renderTree : null;
            if (tree == null || !tree.Resolved) return 0;

            var flags = (PawnRenderFlags)flagsNow.Invoke(renderer, null) | (PawnRenderFlags)(64 | 32);
            PawnPosture posture = pawn.GetPosture();
            Vector3 at = corpse.DrawPos;
            at.y += pawn.Drawer.SeededYOffset;
            posArgs[0] = at;
            posArgs[1] = posture;
            posArgs[2] = false;
            var lies = (Vector3)bodyPos.Invoke(renderer, posArgs);
            bool showBody = (bool)posArgs[2];
            float angle = posture != PawnPosture.Standing ? renderer.BodyAngle(flags) : 0f;
            Rot4 facing = posture != PawnPosture.Standing ? renderer.LayingFacing() : pawn.Rotation;
            parmArgs[0] = lies;
            parmArgs[1] = angle;
            parmArgs[2] = facing;
            parmArgs[3] = RotDrawMode.Dessicated;
            parmArgs[4] = flags;
            var parms = (PawnDrawParms)drawParms.Invoke(renderer, parmArgs);
            top = lies.y + PawnRenderUtility.AltitudeForLayer(100f);

            int count = 0;
            if (showBody) count = Add(tree, PawnRenderNodeTagDefOf.Body, parms, into, count);
            count = Add(tree, PawnRenderNodeTagDefOf.Head, parms, into, count);
            return count;
        }

        private static int Add(PawnRenderTree tree, PawnRenderNodeTagDef tag, PawnDrawParms parms, Plane[] into, int count)
        {
            if (tag == null || count >= into.Length) return count;
            PawnRenderNode node;
            if (!tree.TryGetNodeByTag(tag, out node) || node == null) return count;
            PawnRenderNodeWorker worker = node.Worker;
            if (worker == null || !worker.CanDrawNow(node, parms)) return count;
            Graphic graphic = node.PrimaryGraphic;
            Mesh mesh = node.GetMesh(parms);
            if (graphic == null || mesh == null) return count;
            Material main = graphic.NodeGetMat(parms);
            Matrix4x4 matrix;
            if (main == null || !tree.TryGetMatrix(node, parms, out matrix)) return count;
            into[count] = new Plane { mesh = mesh, matrix = matrix, main = main };
            return count + 1;
        }
    }
}
