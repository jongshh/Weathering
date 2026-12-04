using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Weathering.Sources
{
    internal static class Described
    {
        internal enum Picture : byte
        {
            Auto,
            Plain,
            None,
        }

        internal static Func<ThingDef, Picture> PictureOf;

        internal delegate bool ShiftOf(ThingDef def, out Vector3 shift);
        internal static ShiftOf OpenShift;

        internal static Func<ThingDef, bool> HasPlanes;

        internal static Action<Building, List<MovingPlane>> Planes;

        internal static Func<Type, bool> Registered;

        internal static Picture Said(ThingDef def)
        {
            Func<ThingDef, Picture> ask = PictureOf;
            return ask != null && def != null ? ask(def) : Picture.Auto;
        }

        internal static bool Draws(ThingDef def)
        {
            Func<ThingDef, bool> ask = HasPlanes;
            return ask != null && def != null && ask(def);
        }

        internal static bool Knows(Type thingClass)
        {
            Func<Type, bool> ask = Registered;
            return ask != null && thingClass != null && ask(thingClass);
        }
    }
}
