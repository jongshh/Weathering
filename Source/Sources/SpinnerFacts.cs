using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace Weathering.Sources
{
    internal struct MovingPlane
    {
        public Material material;
        public Matrix4x4 matrix;
        public bool mirrored;
        public float cells;
    }

    internal static class SpinnerFacts
    {
        internal enum Kind : byte { None, Wind, Water }

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const float Step = 0.03658537f;

        private sealed class Set
        {
            internal Kind kind;
            internal Type comp;
            internal Func<ThingComp, float> spin;
            internal Material blades;
            internal float forward, sideways, width, up, down, blade;
            internal int count;
            internal Func<Set, bool> fill;
            internal bool filled, usable;

            internal bool Ready()
            {
                if (!filled)
                {
                    filled = true;
                    try
                    {
                        usable = fill == null || fill(this);
                    }
                    catch (Exception e)
                    {
                        usable = false;
                        Log.ErrorOnce("[Weathering] Reading how " + (comp != null ? comp.FullName : "a comp") + " draws its turning part failed. It gets no weathering: " + e,
                            unchecked((int)0x57580355 ^ (comp != null ? (comp.FullName ?? "").GetHashCode() : 0)));
                    }
                }
                return usable && spin != null && blades != null;
            }
        }

        private static readonly Dictionary<ThingDef, Set> byDef = new Dictionary<ThingDef, Set>();
        private static readonly Dictionary<Type, Kind> comps = new Dictionary<Type, Kind>();
        private static readonly Dictionary<Type, Set> copies = new Dictionary<Type, Set>();

        private static bool bound;
        private static Set wind, water;
        private static DrawScan.Trace windTrace, waterTrace;

        internal static Kind KindOf(ThingDef def)
        {
            Set set = SetOf(def);
            return set != null ? set.kind : Kind.None;
        }

        private static Set SetOf(ThingDef def)
        {
            if (def == null) return null;
            Set set;
            if (byDef.TryGetValue(def, out set)) return set;
            set = null;
            List<CompProperties> list = def.comps;
            if (list != null)
            {
                for (int i = 0; i < list.Count && set == null; i++)
                {
                    Type compClass = list[i] != null ? list[i].compClass : null;
                    Kind kind = OfComp(compClass);
                    if (kind == Kind.None) continue;
                    if (!copies.TryGetValue(compClass, out set)) set = kind == Kind.Wind ? wind : water;
                    if (set == null) set = new Set { kind = kind, filled = true, usable = false };
                }
            }
            byDef[def] = set;
            return set;
        }

        internal static Kind OfComp(Type compClass)
        {
            if (compClass == null) return Kind.None;
            Kind kind;
            if (comps.TryGetValue(compClass, out kind)) return kind;
            kind = Kind.None;
            try
            {
                if (!bound) Bind();
                MethodInfo draw = DrawScan.Find(compClass, "PostDraw", Type.EmptyTypes);
                MethodInfo own = null;
                for (int depth = 0; draw != null && depth <= 8; depth++)
                {
                    Type by = draw.DeclaringType;
                    if (by == typeof(CompPowerPlantWind)) kind = Kind.Wind;
                    else if (by == typeof(CompPowerPlantWater)) kind = Kind.Water;
                    if (kind != Kind.None || by == typeof(ThingComp)) break;
                    Type up = DrawScan.BaseCalled(draw);
                    if (up == null)
                    {
                        own = draw;
                        break;
                    }
                    if (up == typeof(ThingComp)) own = draw;
                    draw = DrawScan.Find(up, "PostDraw", Type.EmptyTypes);
                }
                if (kind == Kind.None && own != null)
                {
                    Set copy = Copied(own);
                    if (copy != null)
                    {
                        kind = copy.kind;
                        copies[compClass] = copy;
                    }
                }
            }
            catch (Exception e)
            {
                kind = Kind.None;
                Log.ErrorOnce("[Weathering] Looking at how the comp " + compClass.FullName + " draws failed. Its turning parts get no weathering: " + e,
                    unchecked((int)0x57580350 ^ (compClass.FullName ?? "").GetHashCode()));
            }
            comps[compClass] = kind;
            return kind;
        }

        private static Set Copied(MethodInfo draw)
        {
            DrawScan.Trace mine = DrawScan.TraceOf(draw);
            if (mine == null) return null;
            Set made = CopyOf(mine, draw.DeclaringType, wind, windTrace, typeof(CompPowerPlantWind));
            return made ?? CopyOf(mine, draw.DeclaringType, water, waterTrace, typeof(CompPowerPlantWater));
        }

        private static Set CopyOf(DrawScan.Trace mine, Type by, Set game, DrawScan.Trace theirs, Type gameComp)
        {
            if (game == null || theirs == null || by == null) return null;
            if (mine.calls.Count != theirs.calls.Count || mine.own.Count != theirs.own.Count || mine.numbers.Count != theirs.numbers.Count) return null;
            for (int i = 0; i < theirs.calls.Count; i++)
                if (mine.calls[i] != theirs.calls[i]) return null;
            var fields = new Dictionary<FieldInfo, FieldInfo>();
            for (int i = 0; i < theirs.own.Count; i++)
            {
                FieldInfo there = theirs.own[i], here = mine.own[i];
                if (there.FieldType != here.FieldType || there.IsStatic != here.IsStatic) return null;
                FieldInfo was;
                if (fields.TryGetValue(there, out was) && was != here) return null;
                fields[there] = here;
            }
            var numbers = new Dictionary<float, float>();
            for (int i = 0; i < theirs.numbers.Count; i++)
            {
                float was;
                if (numbers.TryGetValue(theirs.numbers[i], out was) && was != mine.numbers[i]) return null;
                numbers[theirs.numbers[i]] = mine.numbers[i];
            }
            FieldInfo turned = Mapped(fields, gameComp.GetField("spinPosition", Any));
            FieldInfo material = Mapped(fields, gameComp.GetField(game.kind == Kind.Wind ? "WindTurbineBladesMat" : "BladesMat", Any));
            if (turned == null || turned.IsStatic || turned.FieldType != typeof(float) || material == null || !material.IsStatic || !typeof(Material).IsAssignableFrom(material.FieldType))
                return null;
            var copy = new Set { kind = game.kind, comp = by, count = game.count };
            copy.fill = set =>
            {
                if (!game.Ready()) return false;
                set.spin = DrawScan.CompReader(turned);
                set.blades = material.GetValue(null) as Material;
                set.forward = Value(fields, numbers, gameComp, game.kind == Kind.Wind ? "VerticalBladeOffset" : "BladeOffset", game.forward);
                set.sideways = Value(fields, numbers, gameComp, "HorizontalBladeOffset", game.sideways);
                set.width = Value(fields, numbers, gameComp, "BladeWidth", game.width);
                set.up = Number(numbers, game.up);
                set.down = Number(numbers, game.down);
                set.blade = Number(numbers, game.blade);
                set.count = Mathf.Clamp(Mathf.RoundToInt(Number(numbers, game.count)), 1, 32);
                return true;
            };
            return copy;
        }

        private static FieldInfo Mapped(Dictionary<FieldInfo, FieldInfo> fields, FieldInfo game)
        {
            FieldInfo found;
            return game != null && fields.TryGetValue(game, out found) ? found : null;
        }

        private static float Value(Dictionary<FieldInfo, FieldInfo> fields, Dictionary<float, float> numbers, Type gameComp, string name, float gameValue)
        {
            FieldInfo found = Mapped(fields, gameComp.GetField(name, Any));
            if (found != null && found.IsStatic && found.FieldType == typeof(float))
                return found.IsLiteral ? (float)found.GetRawConstantValue() : (float)found.GetValue(null);
            return Number(numbers, gameValue);
        }

        private static float Number(Dictionary<float, float> numbers, float gameValue)
        {
            foreach (KeyValuePair<float, float> pair in numbers)
                if (Mathf.Abs(pair.Key - gameValue) < 0.00001f) return pair.Value;
            return gameValue;
        }

        internal static bool Usable(Kind kind)
        {
            if (!bound) Bind();
            Set set = kind == Kind.Wind ? wind : kind == Kind.Water ? water : null;
            return set != null && set.Ready();
        }

        private static ThingComp CompOf(Building thing, Set set)
        {
            List<ThingComp> all = thing.AllComps;
            for (int i = 0; i < all.Count; i++)
                if (set.comp.IsInstanceOfType(all[i])) return all[i];
            return null;
        }

        internal static void Planes(Building thing, List<MovingPlane> into)
        {
            Set set = SetOf(thing.def);
            if (set == null || set.comp == null || !set.Ready()) return;
            ThingComp comp = CompOf(thing, set);
            if (comp == null) return;
            Rot4 rot = thing.Rotation;
            Quaternion turn = rot.AsQuat;
            float spin = set.spin(comp);
            Material blades = set.blades;
            if (set.kind == Kind.Wind)
            {
                Vector3 at = thing.TrueCenter() + rot.FacingCell.ToVector3() * set.forward + rot.RighthandCell.ToVector3() * set.sideways;
                at.y += set.up;
                float width = set.width * Mathf.Sin(spin);
                if (width < 0f) width = -width;
                bool plain = spin % Mathf.PI * 2f < Mathf.PI;
                var scale = new Vector3(width, 1f, 1f);
                into.Add(new MovingPlane { material = blades, matrix = Matrix4x4.TRS(at, turn, scale), mirrored = !plain, cells = set.width });
                at.y -= set.down;
                into.Add(new MovingPlane { material = blades, matrix = Matrix4x4.TRS(at, turn, scale), mirrored = plain, cells = set.width });
                return;
            }
            Vector3 middle = thing.TrueCenter() + rot.FacingCell.ToVector3() * set.forward;
            for (int i = 0; i < set.count; i++)
            {
                float angle = spin + 2f * Mathf.PI * i / set.count;
                float width = Mathf.Abs(set.blade * Mathf.Sin(angle));
                bool plain = angle % (2f * Mathf.PI) < Mathf.PI;
                Vector3 at = middle + Vector3.up * set.up * Mathf.Cos(angle);
                into.Add(new MovingPlane { material = blades, matrix = Matrix4x4.TRS(at, turn, new Vector3(width, 1f, 1f)), mirrored = !plain, cells = set.blade });
            }
        }

        private static void Bind()
        {
            bound = true;
            try
            {
                Type type = typeof(CompPowerPlantWind);
                var set = new Set { kind = Kind.Wind, comp = type, forward = 0.7f, sideways = -0.02f, width = 6.6f, up = Step, down = 2f * Step };
                set.fill = made =>
                {
                    made.spin = DrawScan.CompReader(type.GetField("spinPosition", Any));
                    made.forward = Number(type, "VerticalBladeOffset", made.forward);
                    made.sideways = Number(type, "HorizontalBladeOffset", made.sideways);
                    made.width = Number(type, "BladeWidth", made.width);
                    FieldInfo material = type.GetField("WindTurbineBladesMat", Any);
                    if (material != null && material.IsStatic) made.blades = material.GetValue(null) as Material;
                    if (made.spin == null || made.blades == null)
                        Log.ErrorOnce("[Weathering] The blades of the wind turbine were not found in the game's code. They get no weathering.", 0x57580351);
                    return made.spin != null && made.blades != null;
                };
                wind = set;
                windTrace = DrawScan.TraceOf(type.GetMethod("PostDraw", Any, null, Type.EmptyTypes, null));
            }
            catch (Exception e)
            {
                wind = null;
                Log.ErrorOnce("[Weathering] Reading how the blades of the wind turbine are drawn failed. They get no weathering: " + e, 0x57580352);
            }
            try
            {
                Type type = typeof(CompPowerPlantWater);
                var set = new Set { kind = Kind.Water, comp = type, forward = 2.36f, count = 9, blade = 4f, up = Step };
                set.fill = made =>
                {
                    made.spin = DrawScan.CompReader(type.GetField("spinPosition", Any));
                    made.forward = Number(type, "BladeOffset", made.forward);
                    FieldInfo count = type.GetField("BladeCount", Any);
                    if (count != null && count.IsLiteral && count.FieldType == typeof(int)) made.count = Mathf.Clamp((int)count.GetRawConstantValue(), 1, 32);
                    made.blades = CompPowerPlantWater.BladesMat;
                    if (made.spin == null)
                        Log.ErrorOnce("[Weathering] The wheel of the watermill was not found in the game's code. It gets no weathering.", 0x57580353);
                    return made.spin != null && made.blades != null;
                };
                water = set;
                waterTrace = DrawScan.TraceOf(type.GetMethod("PostDraw", Any, null, Type.EmptyTypes, null));
            }
            catch (Exception e)
            {
                water = null;
                Log.ErrorOnce("[Weathering] Reading how the wheel of the watermill is drawn failed. It gets no weathering: " + e, 0x57580354);
            }
        }

        private static float Number(Type type, string name, float otherwise)
        {
            FieldInfo field = type.GetField(name, Any);
            if (field == null || !field.IsStatic || field.FieldType != typeof(float)) return otherwise;
            return field.IsLiteral ? (float)field.GetRawConstantValue() : (float)field.GetValue(null);
        }
    }
}
