using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Model;
using Weathering.Sources;

namespace Weathering.Render
{
    internal sealed class RealtimeSurvey
    {
        private static byte Most(Amounts a, Amounts b)
        {
            bool ivyStays = Tuning.Current.keepIvy;
            byte x = AutoRule.Drawn(a, ivyStays), y = AutoRule.Drawn(b, ivyStays);
            return x > y ? x : y;
        }

        private static byte Weighed(Amounts a, Amounts b)
        {
            bool ivyStays = Tuning.Current.keepIvy;
            byte x = AutoRule.Weighed(a, ivyStays), y = AutoRule.Weighed(b, ivyStays);
            return x > y ? x : y;
        }

        private const int SearchEvery = 90;
        private const int SearchSlice = 1500;
        private const int WeighEvery = 300;
        private const double WeighMs = 0.12;
        private const int StillAfter = 20;
        private const int SingleUpTo = 256, SingleFrom = 224;
        private const int FullEvery = 30;
        private const int RetryAfterSearches = 20;

        private struct Shown
        {
            public int frame;
            public long moment;
            public Amounts amounts;
            public Amounts other;
            public int sides;
            public bool spinner;
        }

        private struct Look
        {
            public int ready;
            public int weighed;
            public IntVec3 cell;
            public Rot4 rot;
            public bool complete;
            public Material panels;
            public Material upper;
            public int state;
            public float panelWidth;
            public int count;
            public DrawnPlane plane0, plane1;
            public Material over0, over1;
        }

        private struct Motion
        {
            public int value;
            public int frame;
            public int group;
        }

        private static readonly List<DrawnPlane> scratch = new List<DrawnPlane>();
        private static readonly List<SootSource> sootSources = new List<SootSource>();
        private static readonly List<MovingPlane> turning = new List<MovingPlane>();

        internal int doors;
        internal int things;
        internal int panelPairs;
        internal int pictures;
        internal int tops;
        internal int spinners;

        internal static int Weighs;
        internal static long WeighTicks;
        internal static int Kept, Fulls;

        internal int Waiting;
        internal int Transitions;
        internal bool ModeChanged;

        private sealed class Slot
        {
            public Building thing;
            public Building_Door door;
            public Building_TurretGun turret;
            public int id;
            public int index;
            public int pass;
            public bool byTicks;
            public bool weighed;
            public Shown shown;
            public bool looked;
            public Look look;
            public bool moved, upperMoved;
            public Motion motion, upperMotion;
            public Material topOf, topOver;
            public int topReady;
            public bool topRim;
            public float slide, upperSlide;
            public int group, upperGroup;
            public float topAngle;
            public Vector3 topAt;
        }

        private List<Slot> slots = new List<Slot>();
        private List<Slot> fresh = new List<Slot>();
        private readonly List<Building> found = new List<Building>();
        private readonly Dictionary<int, Slot> byId = new Dictionary<int, Slot>();
        private bool byIdMade;
        private int pass;

        private struct Part
        {
            public int item;
            public Slot slot;
            public byte kind;
        }

        private readonly List<Slot> seen = new List<Slot>();
        private readonly List<Part> parts = new List<Part>();
        private bool stale = true;
        private int fullFrame, fullReady, lastTick, weighNext, weighCredit, movingParts;
        private long fullKey;
        private CellRect fullView;
        private bool fullTurning;
        private int ownDoors;
        private int keptDoors, keptThings, keptPairs, keptPictures, keptTops, keptSpinners;

        internal static bool AskEveryFrame;

        internal bool Unchanged;
        private readonly HashSet<int> failed = new HashSet<int>();
        private int nextSearch;
        private int searchAt = -1;
        private bool searchWhole;
        private int searches;
        private bool weighAll;
        private bool single = true;
        private int movable;

        internal int CandidateCount
        {
            get { return slots.Count; }
        }

        internal void SearchAgain()
        {
            nextSearch = 0;
            searchAt = -1;
            searchWhole = true;
            WeighAgain();
        }

        internal int AskAll(Map map)
        {
            nextSearch = 0;
            searchAt = 0;
            searchWhole = true;
            found.Clear();
            Search(map, Time.frameCount);
            FogGrid fog = map.fogGrid;
            int asked = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                Building thing = slot.thing;
                if (thing == null || !thing.Spawned || thing.Map != map || fog.IsFogged(thing.Position)) continue;
                try
                {
                    LookAt(thing, slot.door);
                    TurretTopPlane top;
                    if (slot.turret != null && Weatherable.HasTurretTop(thing) && TurretFacts.Top(slot.turret, out top))
                        MapFor(thing, top.material, Mathf.Max(0.01f, top.size * top.size), false);
                    if (Weatherable.HasParts(thing))
                    {
                        turning.Clear();
                        SpinnerFacts.Planes(thing, turning);
                        Action<Building, List<MovingPlane>> told = Described.Planes;
                        if (told != null) told(thing, turning);
                        for (int p = 0; p < turning.Count; p++) MapFor(thing, turning[p].material, Mathf.Max(0.01f, turning[p].cells), false);
                    }
                    asked++;
                }
                catch (Exception e)
                {
                    Fail(thing, e);
                }
            }
            stale = true;
            return asked;
        }

        internal void Forget(int id)
        {
            stale = true;
            Slot slot = ById(id);
            if (slot == null) return;
            slot.weighed = false;
            slot.looked = false;
        }

        private Slot ById(int id)
        {
            if (!byIdMade)
            {
                byId.Clear();
                for (int i = 0; i < slots.Count; i++) byId[slots[i].id] = slots[i];
                byIdMade = true;
            }
            Slot slot;
            return byId.TryGetValue(id, out slot) ? slot : null;
        }

        private void Take()
        {
            pass++;
            fresh.Clear();
            int at = 0;
            for (int i = 0; i < found.Count; i++)
            {
                Building thing = found[i];
                Slot slot = at < slots.Count ? slots[at] : null;
                if (slot != null && ReferenceEquals(slot.thing, thing))
                {
                    at++;
                }
                else
                {
                    slot = ById(thing.thingIDNumber);
                    if (slot != null && ReferenceEquals(slot.thing, thing))
                    {
                        if (slot.pass != pass) at = slot.index + 1;
                    }
                    else
                    {
                        slot = new Slot { thing = thing, door = thing as Building_Door, turret = thing as Building_TurretGun, id = thing.thingIDNumber };
                        slot.byTicks = DoorFacts.OpensByTicks(slot.door);
                    }
                }
                if (slot.pass == pass) continue;
                slot.pass = pass;
                slot.index = fresh.Count;
                fresh.Add(slot);
            }
            List<Slot> old = slots;
            slots = fresh;
            fresh = old;
            fresh.Clear();
            byIdMade = false;
            stale = true;
            found.Clear();
        }

        internal void WeighAgain()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                slot.weighed = false;
                slot.looked = false;
                slot.moved = false;
                slot.upperMoved = false;
            }
            failed.Clear();
            weighAll = true;
            stale = true;
        }

        internal void Changed()
        {
            stale = true;
        }

        internal void ResetCounts()
        {
            doors = 0;
            things = 0;
            panelPairs = 0;
            pictures = 0;
            tops = 0;
            spinners = 0;
        }

        internal void Fail(Building thing, Exception e)
        {
            if (thing == null) return;
            failed.Add(thing.thingIDNumber);
            stale = true;
            Log.ErrorOnce("[Weathering] Drawing the weathering of " + thing.def.defName + " failed. It is left out; the others are not affected: " + e,
                0x57590000 + thing.def.shortHash);
        }

        internal void Search(Map map, int frame)
        {
            if (searchAt < 0 && (frame >= nextSearch || frame < nextSearch - SearchEvery))
            {
                nextSearch = frame + SearchEvery;
                searchAt = 0;
                found.Clear();
            }
            if (searchAt < 0) return;
            Meter.Begin(Meter.Search);
            try
            {
                List<Thing> all = map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial);
                int count = all != null ? all.Count : 0;
                int end = searchWhole ? count : Math.Min(count, searchAt + SearchSlice);
                for (int i = searchAt; i < end; i++)
                {
                    Thing thing = all[i];
                    var building = thing as Building;
                    if (building == null) continue;
                    if (Weatherable.HasTurretTop(building) || Weatherable.HasParts(building))
                    {
                        found.Add(building);
                        continue;
                    }
                    if (thing.def.drawerType != DrawerType.RealtimeOnly) continue;
                    if (Weatherable.IsDoor(building) || Weatherable.IsRealtimeObject(building)) found.Add(building);
                }
                searchAt = end;
                if (end < count) return;
                Take();
                searchAt = -1;
                searchWhole = false;
                if (++searches % RetryAfterSearches == 0) failed.Clear();
            }
            finally
            {
                Meter.End(Meter.Search);
            }
        }

        internal void Collect(Map map, MapDrawLayer_WeatheringDriver driver, MapDrawLayer_WeatheringDriver.Moment moment, List<RealtimeItem> items, int frame)
        {
            Waiting = 0;
            Transitions = 0;
            ModeChanged = false;
            Unchanged = false;
            if (slots.Count == 0)
            {
                items.Clear();
                stale = true;
                return;
            }
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(3);
            bool forced = WeatheringModel.Forced.HasValue;
            long key = moment.stamp ^ ((long)moment.epoch << 20) ^ ((long)moment.weather.Packed << 44) ^ (forced ? ForcedKey() : 0L);
            TickManager ticks = Find.TickManager;
            int tick = ticks != null ? ticks.TicksGame : 0;
            bool ticked = tick != lastTick || AskEveryFrame;
            lastTick = tick;
            bool keep = !stale && !weighAll && frame > fullFrame && frame - fullFrame < FullEvery && key == fullKey && view == fullView
                && MapCache.ReadyVersion == fullReady && !fullTurning;
            if (keep && Refresh(map, driver, moment, items, frame, key, forced, ticked))
            {
                Kept++;
                return;
            }
            Fulls++;
            Full(map, driver, moment, items, frame, key, forced, view);
        }

        private static bool Same(Amounts a, Amounts b)
        {
            return a.moss == b.moss && a.grime == b.grime && a.soot == b.soot && a.rust == b.rust && a.dust == b.dust && a.ivy == b.ivy;
        }

        private bool Refresh(Map map, MapDrawLayer_WeatheringDriver driver, MapDrawLayer_WeatheringDriver.Moment moment, List<RealtimeItem> items, int frame,
            long key, bool forced, bool ticked)
        {
            bool changed = false;
            int count = seen.Count;
            if (count > 0)
            {
                weighCredit += count;
                int due = weighCredit / (WeighEvery - FullEvery);
                weighCredit -= due * (WeighEvery - FullEvery);
                double box = Meter.FrameMs >= Meter.BakeBudgetMs ? 0.0 : WeighMs;
                long began = 0L;
                for (int k = 0; k < due; k++)
                {
                    if (weighNext >= count) weighNext = 0;
                    Slot slot = seen[weighNext++];
                    Building thing = slot.thing;
                    if (thing == null || !thing.Spawned || thing.Map != map)
                    {
                        stale = true;
                        return false;
                    }
                    try
                    {
                        long start = Meter.Now();
                        if (began == 0L) began = start;
                        Shown entry = Weigh(map, thing, slot.door, driver, moment, forced);
                        driver.Mark(slot.id, Most(entry.amounts, entry.other), Weighed(entry.amounts, entry.other));
                        entry.moment = key;
                        entry.frame = frame;
                        bool same = Same(entry.amounts, slot.shown.amounts) && Same(entry.other, slot.shown.other) && entry.sides == slot.shown.sides
                            && entry.spinner == slot.shown.spinner;
                        slot.shown = entry;
                        long end = Meter.Now();
                        Weighs++;
                        WeighTicks += end - start;
                        if (!same)
                        {
                            stale = true;
                            return false;
                        }
                        if (Meter.Ms(end - began) >= box) break;
                    }
                    catch (Exception e)
                    {
                        Fail(thing, e);
                        return false;
                    }
                }
            }

            if (ticked || ownDoors > 0 || (!single && movingParts > 0))
            {
                movingParts = 0;
                for (int i = 0; i < parts.Count; i++)
                {
                    Part part = parts[i];
                    Slot slot = part.slot;
                    try
                    {
                        if (part.kind == 0)
                        {
                            float slide = slot.slide;
                            if (ticked || !slot.byTicks)
                            {
                                int whole;
                                slide = DoorFacts.Slide(slot.door, out whole);
                                if (((slide >= 0f ? 1 : 0) | (whole << 1)) != slot.look.state)
                                {
                                    stale = true;
                                    return false;
                                }
                            }
                            int group = single ? 1 : Moving(ref slot.moved, ref slot.motion, (int)(slide * 100000f), frame);
                            if (slide != slot.slide || group != slot.group)
                            {
                                RealtimeItem item = items[part.item];
                                item.slide = slide;
                                item.group = group;
                                items[part.item] = item;
                                slot.slide = slide;
                                slot.group = group;
                                changed = true;
                            }
                            if (group == 1) movingParts++;
                        }
                        else if (part.kind == 3)
                        {
                            if (ticked || !slot.byTicks)
                            {
                                int whole;
                                float slide = DoorFacts.Slide(slot.door, out whole);
                                if (((slide >= 0f ? 1 : 0) | (whole << 1)) != slot.look.state)
                                {
                                    stale = true;
                                    return false;
                                }
                            }
                        }
                        else if (part.kind == 1)
                        {
                            float slide = slot.upperSlide;
                            if (ticked || !slot.byTicks)
                            {
                                slide = DoorFacts.UpperSlide(slot.door);
                                if (slide < 0f)
                                {
                                    stale = true;
                                    return false;
                                }
                            }
                            int group = single ? 1 : Moving(ref slot.upperMoved, ref slot.upperMotion, (int)(slide * 100000f), frame);
                            if (slide != slot.upperSlide || group != slot.upperGroup)
                            {
                                RealtimeItem item = items[part.item];
                                item.slide = slide;
                                item.group = group;
                                items[part.item] = item;
                                slot.upperSlide = slide;
                                slot.upperGroup = group;
                                changed = true;
                            }
                            if (group == 1) movingParts++;
                        }
                        else
                        {
                            TurretTopPlane plane = default(TurretTopPlane);
                            float angle = slot.topAngle;
                            Vector3 at = slot.topAt;
                            if (ticked)
                            {
                                if (!TurretFacts.Top(slot.turret, out plane) || !ReferenceEquals(plane.material, slot.topOf))
                                {
                                    stale = true;
                                    return false;
                                }
                                angle = plane.angle;
                                at = plane.at;
                            }
                            int group = single ? 1 : Moving(ref slot.moved, ref slot.motion, Where(angle, at), frame);
                            if (angle != slot.topAngle || at != slot.topAt || group != slot.group)
                            {
                                RealtimeItem item = items[part.item];
                                if (ticked) item.turret = plane;
                                item.group = group;
                                items[part.item] = item;
                                slot.topAngle = angle;
                                slot.topAt = at;
                                slot.group = group;
                                changed = true;
                            }
                            if (group == 1) movingParts++;
                        }
                    }
                    catch (Exception e)
                    {
                        Fail(slot.thing, e);
                        return false;
                    }
                }
            }
            doors = keptDoors;
            things = keptThings;
            panelPairs = keptPairs;
            pictures = keptPictures;
            tops = keptTops;
            spinners = keptSpinners;
            Unchanged = !changed;
            return true;
        }

        private static int Where(float angle, Vector3 at)
        {
            return (int)(angle * 8f) * 31 + (int)(at.x * 256f) * 17 + (int)(at.z * 256f);
        }

        private void Full(Map map, MapDrawLayer_WeatheringDriver driver, MapDrawLayer_WeatheringDriver.Moment moment, List<RealtimeItem> items, int frame,
            long key, bool forced, CellRect view)
        {
            items.Clear();
            seen.Clear();
            parts.Clear();
            doors = 0;
            things = 0;
            panelPairs = 0;
            pictures = 0;
            tops = 0;
            spinners = 0;
            FogGrid fog = map.fogGrid;
            long weighBegan = 0L;
            double box = Meter.FrameMs >= Meter.BakeBudgetMs ? 0.0 : WeighMs;
            bool weighing = true, all = weighAll;
            weighAll = false;
            movable = 0;
            movingParts = 0;
            ownDoors = 0;
            bool anyFailed = failed.Count > 0, threw = false;
            int ready = MapCache.ReadyVersion;
            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                Building thing = slot.thing;
                if (thing == null || !thing.Spawned || thing.Map != map) continue;
                IntVec3 cell = thing.Position;
                if (!view.Contains(cell) || fog.IsFogged(cell)) continue;
                int id = slot.id;
                if (anyFailed && failed.Contains(id)) continue;

                int before = items.Count, partsBefore = parts.Count, seenBefore = seen.Count, movingBefore = movingParts;
                int pairsBefore = panelPairs, picturesBefore = pictures, topsBefore = tops, spinnersBefore = spinners, movableBefore = movable;
                try
                {
                    Building_Door door = slot.door;
                    bool have = slot.weighed;
                    if (!have || slot.shown.moment != key || frame < slot.shown.frame || frame - slot.shown.frame >= WeighEvery)
                    {
                        if (weighing || all)
                        {
                            long weighStart = Meter.Now();
                            if (weighBegan == 0L) weighBegan = weighStart;
                            Shown entry = Weigh(map, thing, door, driver, moment, forced);
                            driver.Mark(id, Most(entry.amounts, entry.other), Weighed(entry.amounts, entry.other));
                            entry.moment = key;
                            entry.frame = have ? frame : frame - (int)((uint)id % WeighEvery);
                            slot.shown = entry;
                            slot.weighed = true;
                            have = true;
                            long weighEnd = Meter.Now();
                            Weighs++;
                            WeighTicks += weighEnd - weighStart;
                            if (Meter.Ms(weighEnd - weighBegan) >= box) weighing = false;
                        }
                        else
                        {
                            Waiting++;
                        }
                        if (!have) continue;
                    }
                    seen.Add(slot);
                    Amounts amounts = slot.shown.amounts, other = slot.shown.other;
                    int sides = slot.shown.sides;
                    if (!amounts.Visible && !other.Visible) continue;

                    Rot4 turned = thing.Rotation;
                    int whole = 0;
                    float slide = door != null ? DoorFacts.Slide(door, out whole) : -1f;
                    int state = (slide >= 0f ? 1 : 0) | (whole << 1);
                    bool lookedAgain = false;
                    if (!slot.looked || !slot.look.complete || slot.look.ready != ready || slot.look.weighed != slot.shown.frame
                        || slot.look.cell != cell || slot.look.rot != turned || slot.look.state != state)
                    {
                        lookedAgain = true;
                        Look look = LookAt(thing, door);
                        look.ready = ready;
                        look.weighed = slot.shown.frame;
                        look.cell = cell;
                        look.rot = turned;
                        look.state = state;
                        slot.look = look;
                        slot.looked = true;
                    }
                    if (door != null)
                    {
                        if (slide >= 0f && (object)slot.look.panels != null)
                        {
                            int group = single ? 1 : Moving(ref slot.moved, ref slot.motion, (int)(slide * 100000f), frame);
                            parts.Add(new Part { item = items.Count, slot = slot, kind = 0 });
                            items.Add(new RealtimeItem
                            {
                                thing = thing, door = door, panels = true, material = slot.look.panels, amounts = amounts, other = other, sides = sides, slide = slide,
                                panelWidth = slot.look.panelWidth, group = group,
                            });
                            slot.slide = slide;
                            slot.group = group;
                            if (group == 1) movingParts++;
                            if (!slot.byTicks) ownDoors++;
                            panelPairs++;
                            movable++;
                        }
                        else
                        {
                            parts.Add(new Part { item = -1, slot = slot, kind = 3 });
                            if (!slot.byTicks) ownDoors++;
                        }
                        if ((object)slot.look.upper != null)
                        {
                            float upperSlide = DoorFacts.UpperSlide(door);
                            if (upperSlide >= 0f)
                            {
                                int group = single ? 1 : Moving(ref slot.upperMoved, ref slot.upperMotion, (int)(upperSlide * 100000f), frame);
                                parts.Add(new Part { item = items.Count, slot = slot, kind = 1 });
                                items.Add(new RealtimeItem
                                {
                                    thing = thing, door = door, panels = true, upper = true, material = slot.look.upper, amounts = amounts, other = other, sides = sides,
                                    slide = upperSlide, panelWidth = slot.look.panelWidth, group = group,
                                });
                                slot.upperSlide = upperSlide;
                                slot.upperGroup = group;
                                if (group == 1) movingParts++;
                                panelPairs++;
                                movable++;
                            }
                        }
                    }
                    else if (slot.turret != null && amounts.Visible && Weatherable.HasTurretTop(thing))
                    {
                        AddTop(slot, amounts, sides, frame, items);
                    }
                    if (slot.shown.spinner && amounts.Visible) AddSpinner(thing, amounts, sides, items);
                    if (slot.look.count > 0 && (object)slot.look.over0 != null)
                    {
                        items.Add(new RealtimeItem { thing = thing, door = door, plane = slot.look.plane0, material = slot.look.over0, amounts = amounts, other = other, sides = sides });
                        pictures++;
                    }
                    if (slot.look.count > 1 && (object)slot.look.over1 != null)
                    {
                        items.Add(new RealtimeItem { thing = thing, door = door, plane = slot.look.plane1, material = slot.look.over1, amounts = amounts, other = other, sides = sides });
                        pictures++;
                    }
                    if (items.Count == before)
                    {
                        if (thing.def.drawerType == DrawerType.RealtimeOnly) driver.Mark(id, false);
                        continue;
                    }
                    if (lookedAgain && thing.def.drawerType == DrawerType.RealtimeOnly && Most(amounts, other) >= Channel.MinVisible) driver.Mark(id, true);
                    if (door != null) doors++;
                    else things++;
                }
                catch (Exception e)
                {
                    items.RemoveRange(before, items.Count - before);
                    parts.RemoveRange(partsBefore, parts.Count - partsBefore);
                    seen.RemoveRange(seenBefore, seen.Count - seenBefore);
                    movingParts = movingBefore;
                    panelPairs = pairsBefore;
                    pictures = picturesBefore;
                    tops = topsBefore;
                    spinners = spinnersBefore;
                    movable = movableBefore;
                    threw = true;
                    Fail(thing, e);
                }
            }
            bool next = movable <= (single ? SingleUpTo : SingleFrom);
            if (next != single)
            {
                single = next;
                ModeChanged = true;
            }
            fullFrame = frame;
            fullKey = key;
            fullView = view;
            fullReady = ready;
            fullTurning = spinners > 0;
            keptDoors = doors;
            keptThings = things;
            keptPairs = panelPairs;
            keptPictures = pictures;
            keptTops = tops;
            keptSpinners = spinners;
            if (weighNext >= seen.Count) weighNext = 0;
            stale = Waiting > 0 || ModeChanged || threw;
        }

        private static Look LookAt(Building thing, Building_Door door)
        {
            var look = new Look { complete = true };
            scratch.Clear();
            if (door != null)
            {
                Graphic graphic = door.Graphic;
                if (graphic != null)
                {
                    float width = DoorFacts.PanelWidth(door);
                    IntVec2 size = door.def.size;
                    look.panelWidth = width;
                    if (DoorFacts.Slide(door) >= 0f)
                    {
                        float panelWide, panelDeep;
                        Vector3 panelShift;
                        DoorFacts.PanelPlace(door, width, out panelWide, out panelDeep, out panelShift);
                        look.panels = MapFor(door, graphic.MatAt(door.Rotation, door), Mathf.Max(0.01f, panelWide * panelDeep), true);
                        if (look.panels == null) look.complete = false;
                    }
                    Graphic upper = DoorFacts.UpperGraphic(door);
                    if (upper != null)
                    {
                        look.upper = MapFor(door, upper.MatAt(door.Rotation, door), Mathf.Max(0.01f, size.x * width * size.z), true);
                        if (look.upper == null) look.complete = false;
                    }
                }
                DoorFacts.Frame(door, scratch);
            }
            else if (thing.def.drawerType == DrawerType.RealtimeOnly)
            {
                RealtimeFacts.Planes(thing, scratch);
                if (scratch.Count == 0) look.complete = false;
            }
            look.count = Math.Min(2, scratch.Count);
            for (int p = 0; p < look.count; p++)
            {
                DrawnPlane plane = scratch[p];
                Vector2 drawSize = plane.graphic.drawSize;
                Material over = MapFor(thing, plane.graphic.MatAt(plane.rot, thing), Mathf.Max(0.01f, drawSize.x * drawSize.y), false);
                if (over == null) look.complete = false;
                if (p == 0)
                {
                    look.plane0 = plane;
                    look.over0 = over;
                }
                else
                {
                    look.plane1 = plane;
                    look.over1 = over;
                }
            }
            return look;
        }

        private int Moving(ref bool have, ref Motion known, int value, int frame)
        {
            if (!have)
            {
                have = true;
                known = new Motion { value = value, frame = frame - StillAfter };
                return 0;
            }
            if (known.value != value)
            {
                if (known.group == 0) Transitions++;
                known = new Motion { value = value, frame = frame, group = 1 };
                return 1;
            }
            int group = frame >= known.frame && frame - known.frame < StillAfter ? 1 : 0;
            if (group != known.group)
            {
                Transitions++;
                known.group = group;
            }
            return group;
        }

        private void AddTop(Slot slot, Amounts amounts, int sides, int frame, List<RealtimeItem> items)
        {
            Building_TurretGun turret = slot.turret;
            try
            {
                TurretTopPlane plane;
                if (!TurretFacts.Top(turret, out plane)) return;
                bool rim = OverlayMaterials.IsRimOnly(turret.def);
                if ((object)slot.topOver == null || !ReferenceEquals(slot.topOf, plane.material) || slot.topReady != MapCache.ReadyVersion || slot.topRim != rim)
                {
                    slot.topRim = rim;
                    slot.topOver = MapFor(turret, plane.material, Mathf.Max(0.01f, plane.size * plane.size), false);
                    slot.topOf = plane.material;
                    slot.topReady = MapCache.ReadyVersion;
                }
                Material over = slot.topOver;
                if ((object)over == null) return;
                int group = single ? 1 : Moving(ref slot.moved, ref slot.motion, Where(plane.angle, plane.at), frame);
                parts.Add(new Part { item = items.Count, slot = slot, kind = 2 });
                items.Add(new RealtimeItem { thing = turret, top = true, turret = plane, material = over, amounts = amounts, other = amounts, sides = sides, group = group });
                slot.topAngle = plane.angle;
                slot.topAt = plane.at;
                slot.group = group;
                if (group == 1) movingParts++;
                tops++;
                movable++;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Following the top of a turret failed (" + turret.def.defName + "). Its top gets no weathering: " + e,
                    0x575A0000 + turret.def.shortHash);
            }
        }

        private void AddSpinner(Building thing, Amounts amounts, int sides, List<RealtimeItem> items)
        {
            try
            {
                turning.Clear();
                SpinnerFacts.Planes(thing, turning);
                Action<Building, List<MovingPlane>> told = Described.Planes;
                if (told != null) told(thing, turning);
                for (int i = 0; i < turning.Count; i++)
                {
                    MovingPlane plane = turning[i];
                    Material over = MapFor(thing, plane.material, Mathf.Max(0.01f, plane.cells), false);
                    if (over == null) continue;
                    items.Add(new RealtimeItem { thing = thing, moving = true, free = plane, index = i, material = over, amounts = amounts, other = amounts, sides = sides, group = 1 });
                    spinners++;
                    movable++;
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Weathering] Following the turning part of " + thing.def.defName + " failed. That part gets no weathering: " + e,
                    0x575F0000 + thing.def.shortHash);
            }
        }

        private static long ForcedKey()
        {
            Amounts forced = WeatheringModel.Forced.Value;
            return 1L + forced.moss + ((long)forced.grime << 8) + ((long)forced.soot << 16) + ((long)forced.rust << 24) + ((long)forced.dust << 32) + ((long)forced.ivy << 40);
        }

        private static Shown Weigh(Map map, Building thing, Building_Door door, MapDrawLayer_WeatheringDriver driver, MapDrawLayer_WeatheringDriver.Moment moment, bool forced)
        {
            int id = thing.thingIDNumber;
            bool burned = driver.Memory.NoteBurning(id, moment.epoch, moment.stamp, BuildingState.Burning(thing));
            sootSources.Clear();
            SootFacts.Collect(map, CellRect.CenteredOn(thing.Position, Mathf.CeilToInt(SootRule.MaxDistance)), moment.facts, sootSources);
            byte soot = WeatheringModel.SootFor(thing, thing.Position, sootSources, moment.facts, moment.epochTick, burned);
            float health = BuildingState.Health(thing);
            Place first, second;
            int sides;
            if (door != null)
            {
                Weatherable.DoorPlaces(thing, out first, out second);
                sides = 15;
            }
            else
            {
                first = Weatherable.PlaceOf(map, thing.Position);
                second = first;
                sides = Weatherable.ObjectSides(thing);
            }
            Amounts amounts = At(thing, first, sides, soot, health, driver, moment, forced);
            Amounts other = second == first ? amounts : At(thing, second, sides, soot, health, driver, moment, forced);
            return new Shown { amounts = amounts, other = other, sides = sides, spinner = Weatherable.HasParts(thing) };
        }

        private static Amounts At(Building thing, Place place, int sides, byte soot, float health, MapDrawLayer_WeatheringDriver driver,
            MapDrawLayer_WeatheringDriver.Moment moment, bool forced)
        {
            Amounts amounts = WeatheringModel.AmountsFor(thing, place, moment.facts, moment.epochTick);
            int kept = sides;
            if (!forced) amounts = driver.Memory.Settle(Places.Key(thing.thingIDNumber, place), moment.epoch, moment.stamp, amounts, sides, health, out kept);
            if (kept == 0) amounts = default(Amounts);
            else amounts = WeatheringModel.Edited(thing, place, moment.facts, WeatheringModel.Weathered(amounts, moment.weather, place));
            amounts.soot = soot;
            return amounts;
        }

        private static Material MapFor(Thing of, Material main, float cells, bool pair)
        {
            var source = main != null ? main.mainTexture as Texture2D : null;
            if (source == null) return null;
            float pixelsPerCell = Mathf.Sqrt(source.width * (float)source.height / cells);
            MapCache.Entry entry = MapCache.GetOutline(source, AtlasLayout.Single, pixelsPerCell, pair, OverlayMaterials.IsRimOnly(of.def));
            return entry.state == MapCache.State.Ready ? entry.over : null;
        }
    }
}
