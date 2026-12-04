using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace Weathering.Sources
{
    internal static class DoorFacts
    {
        internal enum Way : byte
        {
            None,
            Plain,
            Supported,
            MultiTile,
            Whole,
        }

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static bool bound;
        private static Func<Building_Door, float> openPct;
        private static Func<Building_Door, int> sinceOpen;
        private static MethodInfo openGetter;
        private static readonly HashSet<Type> ownOpen = new HashSet<Type>();
        private static Func<Building_Door, bool> drawsPanels;
        private static FieldInfo stuckOpen;
        private static float slideEnd = 0.45f;
        private static float upperAltitude = AltitudeLayer.DoorMoveable.AltitudeFor() + 0.01829268f;
        private static readonly Type[] JamArgs = { typeof(Rot4) };
        private static readonly Dictionary<Type, bool> jams = new Dictionary<Type, bool>();
        private static readonly Dictionary<Type, Way> ways = new Dictionary<Type, Way>();
        private static readonly Dictionary<ThingDef, Way> waysByDef = new Dictionary<ThingDef, Way>();
        private static readonly HashSet<Type> onUnitPlane = new HashSet<Type>();
        private static readonly HashSet<Type> ownPanels = new HashSet<Type>();

        internal static bool Usable
        {
            get
            {
                if (!bound) Bind();
                return openPct != null;
            }
        }

        internal static Way WayOf(Type type)
        {
            if (type == null || !Usable) return Way.None;
            Way way;
            if (ways.TryGetValue(type, out way)) return way;
            way = Way.None;
            try
            {
                MethodInfo draw = DrawScan.Find(type, "DrawAt", RealtimeFacts.DrawArgs);
                for (int depth = 0; draw != null && depth <= 8; depth++)
                {
                    Type by = draw.DeclaringType;
                    if (by == typeof(Building_Door)) way = Way.Plain;
                    else if (by == typeof(Building_SupportedDoor)) way = Way.Supported;
                    else if (by == typeof(Building_MultiTileDoor)) way = Way.MultiTile;
                    if (way != Way.None) break;
                    Type up = DrawScan.BaseCalled(draw);
                    if (up == null) break;
                    draw = DrawScan.Find(up, "DrawAt", RealtimeFacts.DrawArgs);
                }
                if (way == Way.Plain && type != typeof(Building_Door))
                {
                    MethodInfo own = DrawScan.Find(type, "DrawAt", RealtimeFacts.DrawArgs);
                    MethodInfo panels = DrawScan.Find(type, "get_CanDrawMovers", Type.EmptyTypes);
                    if (own != null && own.DeclaringType != typeof(Building_Door) && panels != null && panels.DeclaringType != typeof(Building_Door)
                        && DrawScan.Calls(own, typeof(Graphic), "Draw"))
                        way = Way.Whole;
                }
                if (way == Way.None)
                {
                    MethodInfo own = DrawScan.Find(type, "DrawAt", RealtimeFacts.DrawArgs);
                    Type by = own != null ? own.DeclaringType : null;
                    if (by != null && by != typeof(Building_Door) && typeof(Building_Door).IsAssignableFrom(by)
                        && DrawScan.Calls(own, typeof(Graphic), "MatAt") && DrawScan.Calls(own, typeof(Graphics), "DrawMesh")
                        && DrawScan.Reads(own, typeof(MeshPool), "plane10") && !DrawScan.Calls(own, typeof(Building_Door), "DrawMovers"))
                    {
                        way = Way.Whole;
                        onUnitPlane.Add(type);
                    }
                }
                if (way == Way.None)
                {
                    MethodInfo own = DrawScan.Find(type, "DrawAt", RealtimeFacts.DrawArgs);
                    Type by = own != null ? own.DeclaringType : null;
                    if (by != null && by != typeof(Building_Door) && typeof(Building_Door).IsAssignableFrom(by))
                    {
                        var bodies = new List<MethodBase> { own };
                        bodies.AddRange(DrawScan.OwnCalled(own));
                        bool material = false, draws = false, mesh = false, game = false;
                        for (int i = 0; i < bodies.Count; i++)
                        {
                            material |= DrawScan.Calls(bodies[i], typeof(Graphic), "MatAt");
                            draws |= DrawScan.Calls(bodies[i], typeof(Graphics), "DrawMesh");
                            mesh |= DrawScan.Calls(bodies[i], typeof(MeshPool), "GridPlane");
                            game |= DrawScan.Calls(bodies[i], typeof(Building_Door), "DrawMovers");
                        }
                        if (material && draws && mesh && !game)
                        {
                            way = Way.Plain;
                            ownPanels.Add(type);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                way = Way.None;
                Log.ErrorOnce("[Weathering] Looking at how " + type.FullName + " draws itself failed. Doors of that class get no weathering: " + e,
                    unchecked((int)0x57580310 ^ (type.FullName ?? "").GetHashCode()));
            }
            ways[type] = way;
            return way;
        }

        internal static Way WayFor(Building_Door door)
        {
            ThingDef def = door.def;
            Way way;
            if (waysByDef.TryGetValue(def, out way)) return way;
            NoteOpen(door.GetType());
            Described.Picture said = Described.Said(def);
            way = said == Described.Picture.Plain ? (Usable ? Way.Whole : Way.None) : said == Described.Picture.None ? Way.None : WayOf(door.GetType());
            if (way == Way.Whole && said != Described.Picture.Plain && onUnitPlane.Contains(door.GetType()) && !UnitPicture(def)) way = Way.None;
            waysByDef[def] = way;
            return way;
        }

        private static void NoteOpen(Type type)
        {
            if (openGetter == null || type == null || ownOpen.Contains(type)) return;
            try
            {
                PropertyInfo open = type.GetProperty("OpenPct", Any);
                MethodInfo getter = open != null ? open.GetGetMethod(true) : null;
                if (getter == null || getter.GetBaseDefinition() != openGetter || getter.DeclaringType != typeof(Building_Door)) ownOpen.Add(type);
            }
            catch (Exception)
            {
                ownOpen.Add(type);
            }
        }

        private static float OpenOf(Building_Door door)
        {
            if (sinceOpen != null && sinceOpen(door) == 0 && (ownOpen.Count == 0 || !ownOpen.Contains(door.GetType()))) return 0f;
            return openPct(door);
        }

        internal static bool OpensByTicks(Building_Door door)
        {
            if (door == null || !Usable || sinceOpen == null) return false;
            WayFor(door);
            return !ownOpen.Contains(door.GetType());
        }

        private static bool UnitPicture(ThingDef def)
        {
            Graphic graphic = def.graphic;
            GraphicData data = def.graphicData;
            if (graphic == null || data == null) return false;
            return Mathf.Abs(graphic.drawSize.x - 1f) < 0.001f && Mathf.Abs(graphic.drawSize.y - 1f) < 0.001f && graphic.ShouldDrawRotated
                && data.drawOffset == Vector3.zero;
        }

        internal static void PanelPlace(Building_Door door, float panelWidth, out float wide, out float deep, out Vector3 shift)
        {
            IntVec2 size = door.def.size;
            wide = size.x * panelWidth;
            deep = size.z;
            shift = Vector3.zero;
            if (ownPanels.Count == 0 || !ownPanels.Contains(door.GetType())) return;
            Graphic graphic = door.Graphic;
            if (graphic == null) return;
            wide = graphic.drawSize.x;
            deep = graphic.drawSize.y;
            shift = graphic.DrawOffset(door.Rotation);
            shift.y = 0f;
        }

        internal static float PanelLift(Building_Door door)
        {
            return ownPanels.Count > 0 && ownPanels.Contains(door.GetType()) ? Altitudes.AltInc : 0f;
        }

        internal static void Forget()
        {
            waysByDef.Clear();
        }

        internal static float Slide(Building_Door door)
        {
            int picture;
            return Slide(door, out picture);
        }

        internal static float Slide(Building_Door door, out int picture)
        {
            picture = 0;
            if (!Usable) return -1f;
            Way way = WayFor(door);
            if (way == Way.None) return -1f;
            if (way == Way.Whole)
            {
                float shown = OpenOf(door);
                if (!(shown >= 0f)) shown = 0f;
                if (shown > 1f) shown = 1f;
                Vector3 shift;
                Described.ShiftOf moves = Described.OpenShift;
                if (moves != null && moves(door.def, out shift)) picture = 1 + (int)(shown * 4096f);
                else picture = shown <= 0f ? 1 : 0;
                return -1f;
            }
            var jam = door as Building_JammedDoor;
            if (jam != null && jam.Jammed) return -1f;
            float open = OpenOf(door);
            if (!(open >= 0f)) open = 0f;
            if (open > 1f) open = 1f;
            if (way == Way.MultiTile)
            {
                if (stuckOpen != null && door is Building_MultiTileDoor && (bool)stuckOpen.GetValue(door)) return -1f;
                return 0.25f + 0.35f * open;
            }
            if (ownPanels.Count > 0 && ownPanels.Contains(door.GetType())) return open > 0f ? -1f : 0f;
            if (drawsPanels != null && !drawsPanels(door)) return -1f;
            return slideEnd * open;
        }

        internal static float UpperSlide(Building_Door door)
        {
            if (!Usable || UpperGraphic(door) == null) return -1f;
            if (stuckOpen != null && door is Building_MultiTileDoor && (bool)stuckOpen.GetValue(door)) return -1f;
            float open = OpenOf(door) * 2.5f;
            if (!(open >= 0f)) open = 0f;
            if (open > 1f) open = 1f;
            return 0.25f + 0.35f * open;
        }

        internal static Graphic UpperGraphic(Building_Door door)
        {
            BuildingProperties props = door.def.building;
            return props != null && props.upperMoverGraphic != null && WayFor(door) == Way.MultiTile ? props.upperMoverGraphic.Graphic : null;
        }

        internal static float UpperAltitude
        {
            get
            {
                if (!bound) Bind();
                return upperAltitude;
            }
        }

        internal static float PanelWidth(Building_Door door)
        {
            return WayFor(door) == Way.MultiTile ? 0.5f : 1f;
        }

        private static bool JamFollowed(Type comp)
        {
            bool answer;
            if (jams.TryGetValue(comp, out answer)) return answer;
            answer = false;
            MethodInfo draw = DrawScan.Find(comp, "DrawJammed", JamArgs);
            for (int depth = 0; draw != null && depth <= 8; depth++)
            {
                if (draw.DeclaringType == typeof(CompLabyrinthDoor))
                {
                    answer = true;
                    break;
                }
                Type up = DrawScan.BaseCalled(draw);
                if (up == null) break;
                draw = DrawScan.Find(up, "DrawJammed", JamArgs);
            }
            jams[comp] = answer;
            return answer;
        }

        internal static void Frame(Building_Door door, List<DrawnPlane> into)
        {
            Way way = WayFor(door);
            if (way == Way.Whole)
            {
                Graphic whole = door.Graphic;
                if (whole == null || !Usable) return;
                float open = OpenOf(door);
                if (!(open >= 0f)) open = 0f;
                if (open > 1f) open = 1f;
                Vector3 shift = Vector3.zero;
                Described.ShiftOf moves = Described.OpenShift;
                bool told = moves != null && moves(door.def, out shift);
                if (!told)
                {
                    if (open > 0f) return;
                    shift = Vector3.zero;
                }
                into.Add(new DrawnPlane { graphic = whole, at = door.DrawPos + shift * open, rot = door.Rotation });
                return;
            }
            var jam = door as Building_JammedDoor;
            if (jam != null && jam.Jammed && way != Way.None)
            {
                List<ThingComp> comps = door.AllComps;
                for (int i = 0; i < comps.Count; i++)
                {
                    var drawer = comps[i] as CompLabyrinthDoor;
                    if (drawer == null || !JamFollowed(drawer.GetType())) continue;
                    CompProperties_LabyrinthDoor jamProps = drawer.Props;
                    Graphic picture = jamProps != null && jamProps.jammed != null ? jamProps.jammed.Graphic : null;
                    if (picture == null) continue;
                    Vector3 where = door.DrawPos;
                    where.y = AltitudeLayer.DoorMoveable.AltitudeFor();
                    into.Add(new DrawnPlane { graphic = picture, at = where, rot = door.Rotation });
                }
            }
            if (way != Way.Supported && way != Way.MultiTile) return;
            BuildingProperties props = door.def.building;
            if (props == null) return;
            Rot4 rot = door.Rotation;
            bool upDown = rot == Rot4.North || rot == Rot4.South;
            Vector3 at = door.DrawPos + (upDown ? props.doorTopHorizontalOffset : props.doorTopVerticalOffset);
            if (props.doorSupportGraphic != null)
            {
                Graphic support = props.doorSupportGraphic.Graphic;
                Vector3 place = at + props.doorSupportGraphicOffset;
                place.y = (upDown ? AltitudeLayer.BuildingOnTop : AltitudeLayer.Blueprint).AltitudeFor() + props.doorSupportGraphicOffset.y;
                if (support != null) into.Add(new DrawnPlane { graphic = support, at = place, rot = rot });
            }
            if (props.doorTopGraphic != null)
            {
                Graphic top = props.doorTopGraphic.Graphic;
                Vector3 place = at + props.doorTopGraphicOffset;
                place.y = AltitudeLayer.Blueprint.AltitudeFor() + props.doorTopGraphicOffset.y;
                if (top != null) into.Add(new DrawnPlane { graphic = top, at = place, rot = rot });
            }
        }

        private static void Bind()
        {
            bound = true;
            try
            {
                Type door = typeof(Building_Door);
                PropertyInfo open = door.GetProperty("OpenPct", Any);
                MethodInfo getOpen = open != null ? open.GetGetMethod(true) : null;
                if (getOpen == null || getOpen.ReturnType != typeof(float))
                {
                    Log.ErrorOnce("[Weathering] Building_Door.OpenPct was not found. Doors get no weathering.", 0x57580301);
                    return;
                }
                var bindOpen = (Func<Building_Door, float>)Delegate.CreateDelegate(typeof(Func<Building_Door, float>), getOpen);

                PropertyInfo panels = door.GetProperty("CanDrawMovers", Any);
                MethodInfo getPanels = panels != null ? panels.GetGetMethod(true) : null;
                if (getPanels != null && getPanels.ReturnType == typeof(bool))
                    drawsPanels = (Func<Building_Door, bool>)Delegate.CreateDelegate(typeof(Func<Building_Door, bool>), getPanels);

                FieldInfo end = door.GetField("VisualDoorOffsetEnd", Any);
                if (end != null && end.IsLiteral && end.FieldType == typeof(float)) slideEnd = (float)end.GetRawConstantValue();

                FieldInfo stuck = typeof(Building_MultiTileDoor).GetField("tmpStuckOpen", Any);
                if (stuck != null && stuck.FieldType == typeof(bool) && !stuck.IsStatic) stuckOpen = stuck;

                FieldInfo upper = typeof(Building_MultiTileDoor).GetField("UpperMoverAltitude", Any);
                if (upper != null && upper.IsStatic && upper.FieldType == typeof(float)) upperAltitude = (float)upper.GetValue(null);

                openGetter = getOpen;
                sinceOpen = DrawScan.Reader<Building_Door, int>("ticksSinceOpen");
                openPct = bindOpen;
            }
            catch (Exception e)
            {
                openPct = null;
                Log.ErrorOnce("[Weathering] Reading how far doors are open failed. Doors get no weathering: " + e, 0x57580302);
            }
        }
    }
}
