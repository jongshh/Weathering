using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Sources
{
    internal static class Weatherable
    {
        internal static bool Is(Building building)
        {
            if (building == null) return false;
            ThingDef def = building.def;
            if (def == null || !WallDef(def)) return false;
            if (def.building != null && def.building.isNaturalRock) return false;
            if (def.drawerType == DrawerType.RealtimeOnly || def.drawerType == DrawerType.None) return false;
            if (def.dontPrint) return false;
            return building.Graphic is Graphic_Linked;
        }

        internal static int ExposedSides(Building building)
        {
            var linked = building.Graphic as Graphic_Linked;
            if (linked == null) return 15;
            int exposed = 0;
            IntVec3 cell = building.Position;
            for (int i = 0; i < 4; i++)
            {
                if (!linked.ShouldLinkWith(cell + GenAdj.CardinalDirections[i], building)) exposed |= 1 << i;
            }
            return exposed;
        }

        internal static int OpenCorners(Building building, int exposed)
        {
            var linked = building.Graphic as Graphic_Linked;
            if (linked == null) return 0;
            int open = 0;
            IntVec3 cell = building.Position;
            for (int c = 0; c < 4; c++)
            {
                int next = (c + 1) & 3;
                if ((exposed & (1 << c)) != 0 || (exposed & (1 << next)) != 0) continue;
                if (!linked.ShouldLinkWith(cell + GenAdj.CardinalDirections[c] + GenAdj.CardinalDirections[next], building)) open |= 1 << c;
            }
            return open;
        }

        internal static bool Stamped(Building building)
        {
            if (building.def.IsWall) return true;
            var linked = building.Graphic as Graphic_Linked;
            if (linked == null) return true;
            int exposed = ExposedSides(building);
            return (exposed & ~LinkTiles.Reached(linked, building, ~exposed & 15)) == 0;
        }

        internal static bool TilesKnown(Building building)
        {
            if (building.def.IsWall) return true;
            var linked = building.Graphic as Graphic_Linked;
            return linked == null || LinkTiles.Known(linked, building);
        }

        internal static Owner OwnerOf(Building building)
        {
            Faction faction = building.Faction;
            if (faction == null || faction.Hidden) return Owner.Ruin;
            return faction.IsPlayer ? Owner.Player : Owner.Faction;
        }

        internal static Owner OwnerOf(Map map)
        {
            if (map == null) return Owner.Ruin;
            if (map.IsPlayerHome) return Owner.Player;
            Faction faction = map.ParentFaction;
            if (faction == null || faction.Hidden) return Owner.Ruin;
            return faction.IsPlayer ? Owner.Player : Owner.Faction;
        }

        internal static bool IsBridge(Map map, IntVec3 cell)
        {
            TerrainDef terrain = map.terrainGrid.TerrainAt(cell);
            return terrain != null && terrain.bridge;
        }

        internal static Material BridgeProps(Map map, TerrainGrid grid, IntVec3 cell, TerrainDef foundation)
        {
            if (!PropsBelow(map, grid, cell)) return null;
            var east = new IntVec3(cell.x + 1, 0, cell.z);
            bool goesOn = east.InBounds(map) && PropsBelow(map, grid, east);
            bool space = map.generatorDef != null && map.generatorDef.renderWorld;
            Graphic graphic = goesOn
                ? (space ? foundation.spaceBridgePropsLoopGraphic : foundation.bridgePropsLoopGraphic)
                : (space ? foundation.spaceBridgePropsRightGraphic : foundation.bridgePropsRightGraphic);
            return graphic != null ? graphic.MatSingle : null;
        }

        private static bool PropsBelow(Map map, TerrainGrid grid, IntVec3 cell)
        {
            TerrainDef foundation = grid.FoundationAt(cell);
            if (foundation == null || !foundation.bridge) return false;
            var below = new IntVec3(cell.x, 0, cell.z - 1);
            if (!below.InBounds(map) || grid.FoundationAt(below) != null) return false;
            TerrainDef under = grid.TerrainAt(below);
            if (under == null) return false;
            if (under.passability == Traversability.Impassable) return true;
            TerrainDef plain = TerrainDefOf.Bridge;
            return plain != null && below.SupportsStructureType(map, plain.terrainAffordanceNeeded);
        }

        internal const float SoilFertility = 0.5f;

        internal static bool IsSoil(TerrainDef terrain)
        {
            return terrain != null && !terrain.IsFloor && !terrain.IsWater && terrain.fertility >= SoilFertility;
        }

        internal static Place PlaceOf(Map map, IntVec3 cell)
        {
            if (map == null || !cell.InBounds(map) || !map.roofGrid.Roofed(cell)) return Place.Sky;
            if (!ShutIn(map, cell)) return Place.Porch;
            return IsSoil(map.terrainGrid.TerrainAt(cell)) ? Place.IndoorSoil : Place.Indoor;
        }

        internal static bool? ShutInOverride;

        private static bool roomsFailed;

        private static bool ShutIn(Map map, IntVec3 cell)
        {
            bool? forced = ShutInOverride;
            if (forced.HasValue) return forced.Value;
            return RoomShutIn(map, cell);
        }

        internal static byte StateOf(Map map, IntVec3 cell)
        {
            if (map == null || !cell.InBounds(map)) return (byte)Place.Sky;
            if ((map.linkGrid.LinkFlagsAt(cell) & (LinkFlags.Wall | LinkFlags.Rock)) != 0) return CellStates.Covered;
            if (!map.roofGrid.Roofed(cell)) return (byte)Place.Sky;
            bool holed;
            if (!RoomShutIn(map, cell, out holed)) return (byte)Place.Porch;
            return CellStates.Of(IsSoil(map.terrainGrid.TerrainAt(cell)) ? Place.IndoorSoil : Place.Indoor, holed);
        }

        internal static bool RoomHoled(Map map, IntVec3 cell)
        {
            if (ShutInOverride.HasValue || map == null || !cell.InBounds(map) || !map.roofGrid.Roofed(cell)) return false;
            bool holed;
            return RoomShutIn(map, cell, out holed) && holed;
        }

        private static bool RoomShutIn(Map map, IntVec3 cell)
        {
            bool holed;
            return RoomShutIn(map, cell, out holed);
        }

        private static bool RoomShutIn(Map map, IntVec3 cell, out bool holed)
        {
            holed = false;
            if (roomsFailed) return true;
            try
            {
                Room room = cell.GetRoom(map);
                if (room != null)
                {
                    if (room.PsychologicallyOutdoors) return false;
                    holed = room.OpenRoofCount > 0;
                    return true;
                }
                bool any = false, shut = false;
                for (int i = 0; i < 4; i++)
                {
                    IntVec3 next = cell + GenAdj.CardinalDirections[i];
                    if (!next.InBounds(map)) continue;
                    Room beside = next.GetRoom(map);
                    if (beside == null) continue;
                    any = true;
                    if (beside.PsychologicallyOutdoors) continue;
                    shut = true;
                    if (beside.OpenRoofCount > 0) holed = true;
                }
                return shut || !any;
            }
            catch (Exception e)
            {
                roomsFailed = true;
                Log.Error("[Weathering] Reading the rooms of a map failed. Everything under a roof counts as indoors, as it did: " + e);
                return true;
            }
        }

        internal static void SidesByPlace(Building building, int exposed, out int sky, out int porch, out int soil, out int indoor)
        {
            sky = 0;
            porch = 0;
            soil = 0;
            indoor = 0;
            Map map = building.Map;
            IntVec3 cell = building.Position;
            for (int i = 0; i < 4; i++)
            {
                int bit = 1 << i;
                if ((exposed & bit) == 0) continue;
                Place place = PlaceOf(map, cell + GenAdj.CardinalDirections[i]);
                if (place == Place.Sky) sky |= bit;
                else if (place == Place.Porch) porch |= bit;
                else if (place == Place.IndoorSoil) soil |= bit;
                else indoor |= bit;
            }
        }

        internal static bool MostOpenPlace(Building building, out Place place)
        {
            place = Place.Indoor;
            Map map = building.Map;
            if (map == null) return false;
            Kind kind = KindOf(building.def);
            if (kind == Kind.Wall && (building.def.IsWall || (TilesKnown(building) && Stamped(building))))
            {
                int sky, porch, soil, indoor;
                SidesByPlace(building, ExposedSides(building), out sky, out porch, out soil, out indoor);
                if (sky != 0) place = Place.Sky;
                else if (porch != 0) place = Place.Porch;
                else if (soil != 0) place = Place.IndoorSoil;
                else if (indoor == 0) return false;
                return true;
            }
            if (kind == Kind.Door)
            {
                Place plus, minus;
                DoorPlaces(building, out plus, out minus);
                place = plus < minus ? plus : minus;
                return true;
            }
            place = PlaceOf(map, building.Position);
            return true;
        }

        internal static int FloorSides(Building building, int sides)
        {
            if (sides == 0) return 0;
            Map map = building.Map;
            if (map == null) return 0;
            Func<TerrainDef, bool> leftOut = FloorFacts.LeftOut;
            int floors = 0;
            IntVec3 cell = building.Position;
            for (int i = 0; i < 4; i++)
            {
                if ((sides & (1 << i)) == 0) continue;
                IntVec3 outside = cell + GenAdj.CardinalDirections[i];
                if (!outside.InBounds(map) || map.fogGrid.IsFogged(outside)) continue;
                TerrainDef terrain = map.terrainGrid.TerrainAt(outside);
                if (terrain != null && terrain.IsFloor && (leftOut == null || !leftOut(terrain))) floors |= 1 << i;
            }
            return floors;
        }

        internal enum Kind : byte
        {
            None,
            Wall,
            Printed,
            Realtime,
            Door,
        }

        private static readonly Dictionary<ThingDef, Kind> kinds = new Dictionary<ThingDef, Kind>();
        private static readonly Dictionary<ThingDef, bool> drawnAsWall = new Dictionary<ThingDef, bool>();

        internal static bool WallDef(ThingDef def)
        {
            if (def == null || def.building == null) return false;
            if (def.IsWall) return true;
            GraphicData graphic = def.graphicData;
            if (graphic == null || graphic.linkType == LinkDrawerType.None) return false;
            bool answer;
            if (drawnAsWall.TryGetValue(def, out answer)) return answer;
            bool solid = (graphic.linkFlags & LinkFlags.Wall) != 0 && def.Fillage == FillCategory.Full && def.passability == Traversability.Impassable;
            bool face = def.coversFloor && def.building.isEdifice && def.altitudeLayer == AltitudeLayer.Building;
            answer = (solid || face) && def.category == ThingCategory.Building && def.size.x == 1 && def.size.z == 1
                && !def.building.isNaturalRock && !def.IsSmoothed && !(def.thingClass != null && typeof(Mineable).IsAssignableFrom(def.thingClass))
                && !(def.thingClass != null && typeof(Building_Door).IsAssignableFrom(def.thingClass));
            drawnAsWall[def] = answer;
            return answer;
        }

        internal static Kind KindOf(ThingDef def)
        {
            if (def == null) return Kind.None;
            Kind kind;
            if (kinds.TryGetValue(def, out kind)) return kind;
            string why;
            kind = Classify(def, out why);
            if (kind == Kind.None && WallDef(def)) return kind;
            kinds[def] = kind;
            return kind;
        }

        internal static Kind Classify(ThingDef def, out string why)
        {
            why = "ok";
            if (def == null || def.category != ThingCategory.Building || def.building == null) { why = "notBuilding"; return Kind.None; }
            if (def.IsFrame || def.IsBlueprint) { why = "frame"; return Kind.None; }
            if (def.building.isNaturalRock) { why = "naturalRock"; return Kind.None; }
            if (def.drawerType == DrawerType.None) { why = "notDrawn"; return Kind.None; }
            bool realtime = def.drawerType == DrawerType.RealtimeOnly;
            if (WallDef(def))
            {
                if (realtime || def.dontPrint) { why = "wallNotPrinted"; return Kind.None; }
                if (!(def.graphic is Graphic_Linked)) { why = "wallNotLinked"; return Kind.None; }
                return Kind.Wall;
            }
            Type thingClass = def.thingClass;
            if (thingClass != null && typeof(Building_Door).IsAssignableFrom(thingClass))
            {
                if (def.graphicData == null) { why = "noGraphic"; return Kind.None; }
                Described.Picture doorSaid = Described.Said(def);
                if (doorSaid == Described.Picture.None) { why = "pictureNone"; return Kind.None; }
                if (doorSaid != Described.Picture.Plain && DoorFacts.WayOf(thingClass) == DoorFacts.Way.None) { why = "ownDrawing"; return Kind.None; }
                return Kind.Door;
            }
            if (!def.useHitPoints && !BuiltFromMaterials(def)) { why = "noHitPoints"; return Kind.None; }
            GraphicData graphic = def.graphicData;
            if (graphic == null) { why = "noGraphic"; return Kind.None; }
            if (def.altitudeLayer == AltitudeLayer.Conduits) { why = "layer"; return Kind.None; }
            if (!realtime) return Kind.Printed;
            Described.Picture said = Described.Said(def);
            if (said == Described.Picture.None) { why = "pictureNone"; return Kind.None; }
            if (said == Described.Picture.Plain || Described.Knows(thingClass)) return Kind.Realtime;
            if (!RealtimeFacts.Followed(thingClass)) { why = "ownDrawing"; return Kind.None; }
            if (RealtimeFacts.UsesOwnGraphic(thingClass) && !RealtimeFacts.PlainGraphic(graphic.graphicClass)) { why = "ownGraphic"; return Kind.None; }
            return Kind.Realtime;
        }

        private static bool BuiltFromMaterials(ThingDef def)
        {
            return def.MadeFromStuff || (def.costList != null && def.costList.Count > 0);
        }

        internal static bool IsObject(Building building)
        {
            if (building == null) return false;
            Kind kind = KindOf(building.def);
            if (kind == Kind.Printed) return true;
            return kind == Kind.Wall && !building.def.IsWall && Is(building) && TilesKnown(building) && !Stamped(building);
        }

        internal static bool IsRealtimeObject(Building building)
        {
            return building != null && KindOf(building.def) == Kind.Realtime;
        }

        internal static bool HasTurretTop(Building building)
        {
            var turret = building as Building_TurretGun;
            if (turret == null || !TurretFacts.Followed(turret.GetType())) return false;
            Kind kind = KindOf(turret.def);
            return kind == Kind.Printed || kind == Kind.Realtime;
        }

        internal static bool HasSpinner(Building building)
        {
            if (building == null || SpinnerFacts.KindOf(building.def) == SpinnerFacts.Kind.None) return false;
            Kind kind = KindOf(building.def);
            return kind == Kind.Printed || kind == Kind.Realtime;
        }

        internal static bool HasParts(Building building)
        {
            if (building == null) return false;
            if (HasSpinner(building)) return true;
            return Described.Draws(building.def) && KindOf(building.def) != Kind.None && KindOf(building.def) != Kind.Wall;
        }

        internal static void ForgetKinds()
        {
            kinds.Clear();
        }

        internal static bool IsDoor(Building building)
        {
            var door = building as Building_Door;
            return door != null && KindOf(door.def) == Kind.Door;
        }

        internal static void DoorPlaces(Building building, out Place plus, out Place minus)
        {
            plus = Place.Indoor;
            minus = Place.Indoor;
            Map map = building.Map;
            if (map == null) return;
            bool vertical = building.Rotation.IsVertical;
            IntVec3 step = vertical ? new IntVec3(0, 0, 1) : new IntVec3(1, 0, 0);
            foreach (IntVec3 cell in building.OccupiedRect())
            {
                if (!cell.InBounds(map)) continue;
                if (!map.roofGrid.Roofed(cell))
                {
                    plus = Place.Sky;
                    minus = Place.Sky;
                    return;
                }
                Place ahead = PlaceOf(map, cell + step), behind = PlaceOf(map, cell - step);
                if (ahead < plus) plus = ahead;
                if (behind < minus) minus = behind;
            }
        }

        internal static int ObjectSides(Building building)
        {
            int sides = 15;
            var linked = building.Graphic as Graphic_Linked;
            if (linked != null)
            {
                IntVec3 cell = building.Position;
                for (int i = 0; i < 4; i++)
                    if (linked.ShouldLinkWith(cell + GenAdj.CardinalDirections[i], building)) sides &= ~(1 << i);
            }
            return sides;
        }

        internal static bool HidesFloor(Building on)
        {
            return on != null && (on.def.Fillage == FillCategory.Full || on.def.coversFloor);
        }

        internal static bool IsOpenFloor(Map map, IntVec3 cell)
        {
            TerrainDef terrain = map.terrainGrid.TerrainAt(cell);
            if (terrain == null || !terrain.IsFloor) return false;
            if (map.fogGrid.IsFogged(cell)) return false;
            return !HidesFloor(map.edificeGrid[cell]);
        }

        internal static int OpenFloorSides(Map map, IntVec3 cell)
        {
            TerrainGrid grid = map.terrainGrid;
            TerrainDef own = grid.TerrainAt(cell);
            int open = 0;
            for (int i = 0; i < 4; i++)
            {
                IntVec3 next = cell + GenAdj.CardinalDirections[i];
                if (!next.InBounds(map)) continue;
                TerrainDef terrain = grid.TerrainAt(next);
                if (terrain == null || terrain.IsFloor) continue;
                if (terrain.IsWater && !own.bridge) continue;
                if (HidesFloor(map.edificeGrid[next])) continue;
                if (Blends(grid, cell, own, next, terrain) || Blends(grid, next, terrain, cell, own)) continue;
                open |= 1 << i;
            }
            return open;
        }

        internal static bool Blends(TerrainGrid grid, IntVec3 into, TerrainDef under, IntVec3 from, TerrainDef over)
        {
            if (over == null || under == null || over == under) return false;
            if (over.edgeType == TerrainDef.TerrainEdgeType.Hard) return false;
            if (over.renderPrecedence < under.renderPrecedence) return false;
            return grid.FoundationAt(into) == null && grid.FoundationAt(from) == null;
        }
    }
}
