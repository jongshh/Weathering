using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace Weathering.Sources
{
    internal struct DrawnPlane
    {
        public Graphic graphic;
        public Vector3 at;
        public Rot4 rot;
    }

    internal static class RealtimeFacts
    {
        private enum Way : byte { None, Plain, BaseFirst, Outfit }

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private const int MaxDepth = 8;
        internal static readonly Type[] DrawArgs = { typeof(Vector3), typeof(bool) };
        private static readonly Type[] PhaseArgs = { typeof(DrawPhase), typeof(Vector3), typeof(bool) };
        private static readonly Type[] WorkerArgs = { typeof(Vector3), typeof(Rot4), typeof(ThingDef), typeof(Thing), typeof(float) };

        private static readonly Dictionary<Type, Way> ways = new Dictionary<Type, Way>();
        private static readonly Dictionary<Type, bool> plainGraphics = new Dictionary<Type, bool>();

        private static bool outfitBound;
        private static FieldInfo outfitBase, outfitBody, outfitBodyChild;
        private static Func<Building_OutfitStand, BodyTypeDef> outfitBodyType;

        private static Way WayOf(Type thingClass)
        {
            if (thingClass == null) return Way.None;
            Way way;
            if (ways.TryGetValue(thingClass, out way)) return way;
            way = Way.None;
            try
            {
                way = WayDeclared(thingClass, DrawScan.Find(thingClass, "DrawAt", DrawArgs), 0);
            }
            catch (Exception e)
            {
                way = Way.None;
                Log.ErrorOnce("[Weathering] Looking at how " + thingClass.FullName + " draws itself failed. Things of that class get no weathering: " + e,
                    unchecked((int)0x57580320 ^ (thingClass.FullName ?? "").GetHashCode()));
            }
            ways[thingClass] = way;
            return way;
        }

        private static Way WayDeclared(Type thingClass, MethodInfo draw, int depth)
        {
            Type by = draw != null ? draw.DeclaringType : null;
            if (by == null) return Way.None;
            if (by == typeof(Thing) || by == typeof(ThingWithComps))
            {
                return PhaseFollowed(thingClass) ? Way.Plain : Way.None;
            }
            if (by == typeof(Building_Bookcase) || by == typeof(Building_HoldingPlatform)
                || by == typeof(Building_BioferriteHarvester) || by == typeof(Building_GravEngine)
                || by == typeof(Building_TurretGun))
                return Way.BaseFirst;
            if (by == typeof(Building_OutfitStand)) return Way.Outfit;
            if (depth >= MaxDepth) return Way.None;
            Type up = DrawScan.BaseCalled(draw);
            if (up == null)
            {
                MethodInfo plain = typeof(Thing).GetMethod("DrawAt", Any, null, DrawArgs, null);
                return plain != null && DrawScan.SameBody(draw, plain) && PhaseFollowed(thingClass) ? Way.Plain : Way.None;
            }
            Way inherited = WayDeclared(thingClass, DrawScan.Find(up, "DrawAt", DrawArgs), depth + 1);
            return inherited == Way.Plain ? Way.BaseFirst : inherited;
        }

        private static bool PhaseFollowed(Type thingClass)
        {
            MethodInfo phase = DrawScan.Find(thingClass, "DynamicDrawPhaseAt", PhaseArgs);
            for (int depth = 0; depth <= MaxDepth; depth++)
            {
                if (phase == null || phase.DeclaringType == typeof(Thing)) return true;
                Type up = DrawScan.BaseCalled(phase);
                if (up == null) return DrawScan.Calls(phase, typeof(Thing), "DrawAt");
                phase = DrawScan.Find(up, "DynamicDrawPhaseAt", PhaseArgs);
            }
            return false;
        }

        internal static string Chain(Type thingClass)
        {
            var text = new System.Text.StringBuilder();
            MethodInfo draw = DrawScan.Find(thingClass, "DrawAt", DrawArgs);
            for (int depth = 0; draw != null && depth <= MaxDepth; depth++)
            {
                Type by = draw.DeclaringType;
                if (text.Length > 0) text.Append('>');
                text.Append(by != null ? by.Name : "?");
                if (by == null || by == typeof(Thing) || by == typeof(ThingWithComps)) break;
                Type up = DrawScan.BaseCalled(draw);
                if (up == null) break;
                draw = DrawScan.Find(up, "DrawAt", DrawArgs);
            }
            return text.ToString();
        }

        internal static bool Followed(Type thingClass)
        {
            return WayOf(thingClass) != Way.None;
        }

        internal static bool UsesOwnGraphic(Type thingClass)
        {
            return WayOf(thingClass) != Way.Outfit;
        }

        internal static bool PlainGraphic(Type graphicClass)
        {
            if (graphicClass == null) return false;
            bool answer;
            if (plainGraphics.TryGetValue(graphicClass, out answer)) return answer;
            try
            {
                MethodInfo worker = DrawScan.Find(graphicClass, "DrawWorker", WorkerArgs);
                MethodInfo mesh = graphicClass.GetMethod("MeshAt", Any, null, new[] { typeof(Rot4) }, null);
                answer = mesh != null && mesh.DeclaringType == typeof(Graphic) && PlainWorker(worker, 0);
            }
            catch (Exception e)
            {
                answer = false;
                Log.ErrorOnce("[Weathering] Looking at how the graphic " + graphicClass.FullName + " draws failed. Things drawn with it every frame get no weathering: " + e,
                    unchecked((int)0x57580330 ^ (graphicClass.FullName ?? "").GetHashCode()));
            }
            plainGraphics[graphicClass] = answer;
            return answer;
        }

        private static bool PlainWorker(MethodInfo worker, int depth)
        {
            Type by = worker != null ? worker.DeclaringType : null;
            if (by == null) return false;
            if (by == typeof(Graphic) || by == typeof(Graphic_Random) || by == typeof(Graphic_Multi_AgeSecs)
                || by == typeof(Graphic_Single_AgeSecs) || by == typeof(Graphic_Multi_BuildingWorking)
                || by == typeof(Graphic_ActivityMask))
                return true;
            if (depth >= MaxDepth) return false;
            Type up = DrawScan.BaseCalled(worker);
            return up != null && PlainWorker(DrawScan.Find(up, "DrawWorker", WorkerArgs), depth + 1);
        }

        internal static void Planes(Building thing, List<DrawnPlane> into)
        {
            Way way = WayOf(thing.GetType());
            if (Described.Said(thing.def) == Described.Picture.Plain) way = Way.Plain;
            if (way == Way.None) return;
            Vector3 at = thing.DrawPos;
            Rot4 rot = thing.Rotation;
            if (way == Way.Outfit)
            {
                OutfitPlanes(thing as Building_OutfitStand, at, rot, into);
                return;
            }
            Graphic graphic = thing.Graphic;
            var random = graphic as Graphic_Random;
            if (random != null) graphic = random.SubGraphicFor(thing);
            if (graphic == null || !PlainGraphic(graphic.GetType()) || graphic is Graphic_Random) return;
            if (thing is Building_Bookcase) at -= Altitudes.AltIncVect * 2f;
            into.Add(new DrawnPlane { graphic = graphic, at = at, rot = rot });
        }

        private static void OutfitPlanes(Building_OutfitStand stand, Vector3 at, Rot4 rot, List<DrawnPlane> into)
        {
            if (stand == null) return;
            if (!outfitBound) BindOutfit();
            if (outfitBase == null || outfitBody == null || outfitBodyType == null) return;
            var basePicture = outfitBase.GetValue(null) as Graphic;
            if (basePicture == null) return;
            bool child = outfitBodyType(stand) == BodyTypeDefOf.Child;
            var body = (child && outfitBodyChild != null ? outfitBodyChild.GetValue(null) : outfitBody.GetValue(null)) as Graphic;
            into.Add(new DrawnPlane { graphic = basePicture, at = child ? new Vector3(at.x, at.y, at.z + 0.2f) : at, rot = rot });
            if (body != null) into.Add(new DrawnPlane { graphic = body, at = new Vector3(at.x, at.y + 0.05f, at.z), rot = rot });
        }

        private static void BindOutfit()
        {
            outfitBound = true;
            try
            {
                Type stand = typeof(Building_OutfitStand);
                outfitBase = Field(stand, "baseGraphic");
                outfitBody = Field(stand, "bodyGraphic");
                outfitBodyChild = Field(stand, "bodyGraphicChild");
                PropertyInfo body = stand.GetProperty("BodyTypeDefForRendering", Any);
                MethodInfo get = body != null ? body.GetGetMethod(true) : null;
                if (get != null && get.ReturnType == typeof(BodyTypeDef))
                    outfitBodyType = (Func<Building_OutfitStand, BodyTypeDef>)Delegate.CreateDelegate(typeof(Func<Building_OutfitStand, BodyTypeDef>), get);
                if (outfitBase == null || outfitBody == null || outfitBodyType == null)
                    Log.ErrorOnce("[Weathering] The pictures of the outfit stand were not found. Outfit stands get no weathering.", 0x57580303);
            }
            catch (Exception e)
            {
                outfitBase = null;
                Log.ErrorOnce("[Weathering] Reading the pictures of the outfit stand failed. Outfit stands get no weathering: " + e, 0x57580304);
            }
        }

        private static FieldInfo Field(Type type, string name)
        {
            FieldInfo field = type.GetField(name, Any);
            return field != null && field.IsStatic && typeof(Graphic).IsAssignableFrom(field.FieldType) ? field : null;
        }
    }
}
