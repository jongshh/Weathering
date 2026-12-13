using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Weathering.Api
{
    public struct WeatheringAmounts
    {
        public float moss;
        public float grime;
        public float soot;
        public float rust;
        public float dust;
    }

    public delegate void WeatheringFactor(Thing thing, ref WeatheringAmounts amounts);

    public struct WeatheringPlane
    {
        public Material material;
        public Matrix4x4 matrix;
        public bool mirrored;
    }

    public delegate void WeatheringDrawing(Thing thing, List<WeatheringPlane> planes);

    public static class WeatheringApi
    {
        public const int Version = 2;

        internal sealed class FactorEntry
        {
            public string owner;
            public WeatheringFactor factor;
        }

        internal sealed class DrawingEntry
        {
            public string owner;
            public Type thingClass;
            public WeatheringDrawing drawing;
        }

        internal static readonly List<FactorEntry> Factors = new List<FactorEntry>();
        internal static readonly List<DrawingEntry> Drawings = new List<DrawingEntry>();

        internal static Func<Map, bool> Active;
        internal static Func<Thing, WeatheringAmounts> Amounts;
        internal static Func<Thing, float> Ivy;
        internal static Action<Map, CellRect> Dirty;
        internal static Action Changed;
        internal static Func<Room, WeatheringAmounts> RoomAmounts;
        internal static Func<Pawn, string> Surroundings;
        internal static Action<Map, int, Predicate<Building>> AutoStep;
        internal static Action<Map> ZoneDraw;

        public static bool IsActive(Map map)
        {
            Func<Map, bool> active = Active;
            return map != null && active != null && active(map);
        }

        public static WeatheringAmounts AmountsFor(Thing thing)
        {
            Func<Thing, WeatheringAmounts> amounts = Amounts;
            return thing != null && amounts != null ? amounts(thing) : default(WeatheringAmounts);
        }

        public static float IvyFor(Thing thing)
        {
            Func<Thing, float> ivy = Ivy;
            return thing != null && ivy != null ? ivy(thing) : 0f;
        }

        public static WeatheringAmounts AmountsIn(Room room)
        {
            Func<Room, WeatheringAmounts> amounts = RoomAmounts;
            return room != null && amounts != null ? amounts(room) : default(WeatheringAmounts);
        }

        public static string DescribeSurroundings(Pawn pawn)
        {
            Func<Pawn, string> surroundings = Surroundings;
            string text = pawn != null && surroundings != null ? surroundings(pawn) : null;
            return text ?? "";
        }

        public static void UpdateAutomaticRestoration(Map map, int ticksGame, Predicate<Building> includes)
        {
            Action<Map, int, Predicate<Building>> step = AutoStep;
            if (map != null && step != null) step(map, ticksGame, includes);
        }

        public static void DrawRestoreZone(Map map)
        {
            Action<Map> draw = ZoneDraw;
            if (map != null && draw != null) draw(map);
        }

        public static bool RegisterFactor(string owner, WeatheringFactor factor)
        {
            if (string.IsNullOrEmpty(owner) || factor == null) return false;
            for (int i = 0; i < Factors.Count; i++)
                if (Factors[i].owner == owner) return false;
            Factors.Add(new FactorEntry { owner = owner, factor = factor });
            Action changed = Changed;
            if (changed != null) changed();
            return true;
        }

        public static void Invalidate(Map map, CellRect rect)
        {
            Action<Map, CellRect> dirty = Dirty;
            if (map != null && dirty != null) dirty(map, rect);
        }

        public static bool RegisterDrawing(string owner, Type thingClass, WeatheringDrawing drawing)
        {
            if (string.IsNullOrEmpty(owner) || thingClass == null || drawing == null) return false;
            for (int i = 0; i < Drawings.Count; i++)
                if (Drawings[i].owner == owner && Drawings[i].thingClass == thingClass) return false;
            Drawings.Add(new DrawingEntry { owner = owner, thingClass = thingClass, drawing = drawing });
            Action changed = Changed;
            if (changed != null) changed();
            return true;
        }
    }
}
