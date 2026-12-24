using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using Verse;
using Weathering.Core;
using Weathering.Sources;

namespace Weathering.Render
{
    internal static class MapCache
    {
        internal enum State { Queued, Working, Ready, Failed }

        internal sealed class Entry
        {
            public Texture2D source;
            public AtlasLayout layout;
            public float pixelsPerCell;
            public bool mirrored;
            public bool rim;
            public State state;
            public Texture2D map;
            public Material material;
            public Material over;
            public string readPath = "none";
            public bool fromDisk;
            public Task<Result> job;
            public bool packed;
            public bool onPage;
            public float uMin, vMin, uSize = 1f, vSize = 1f;
            public byte[] foot;
            public bool seams;
            public bool plain;
            public string identity, sourcePath;
            public bool tried;
            public bool late;
            public long askedAt;
        }

        private struct Staged
        {
            public Entry entry;
            public Texture2D map;
            public int width, height, innerWidth, innerHeight;
            public bool fromDisk;
            public int waited;
        }

        private static readonly Queue<Staged> staged = new Queue<Staged>();

        private struct Fresh
        {
            public Entry entry;
            public Texture2D map;
            public int width, height, innerWidth, innerHeight;
            public bool fromDisk;
            public Color32[][] mips;
            public Color32[] pixels;
        }

        private const int LargePixels = 512 * 512;
        private const double QuietFrameMs = 0.1;
        private static int largeWaits;

        internal static int SeamReads, SeamKnown, SeamLate;
        private static readonly Dictionary<Texture2D, Task<Result>> preparing = new Dictionary<Texture2D, Task<Result>>();
        internal static int PreparedSeen, PreparedRead;
        internal static double PreparedMs;
        private static readonly Color32[] NoPixels = new Color32[0];

        private static readonly Queue<Fresh> fresh = new Queue<Fresh>();
        private const int MostWaited = 240;
        internal static int NotYetOnGpu;

        private sealed class Page
        {
            public Texture2D texture;
            public Material material;
            public bool written;
            public Waylith.Rendering.GpuTextureAllocation gpu;
            public Brutal.VulkanApi.VkFormat format;
        }

        internal sealed class Result
        {
            public Color32[] pixels;
            public int width;
            public int height;
            public int innerWidth;
            public int innerHeight;
            public bool fromDisk;
            public byte[] foot;
            public bool plain;
            public Color32[][] mips;
            public bool needSource;
            public Exception error;
            public Exception cacheError;
            public long doneAt;
        }

        private static int maxWorking = PrepRule.PlayWorkers;
        private static readonly Stack<Scratch> scratches = new Stack<Scratch>();
        private const long MostScratch = 24L * 1024L * 1024L;
        private static bool lent;
        private const int RetireFrames = 4;
        private const int RetireMost = 16;
        private const double BusyFrameMs = 0.3;
        private const int MaxSkipped = 3;
        private const int FramePixels = 48 * 1024;
        private static int skipped;
        private const int TrimEveryWrites = 32;

        internal static long WorkMakeTicks, WorkDiskTicks, WorkTicks, WaitTicks, LagTicks, FirstAsked, LastReady, MadePixels;
        internal static int WorkMade, WorkRead, Asked, BusySkips;
        internal static int PictureKnown, PictureRead;
        internal static int CapMb = CacheCapRule.DefaultMb;

        internal static void ResetTiming()
        {
            WorkMakeTicks = WorkDiskTicks = WorkTicks = WaitTicks = LagTicks = FirstAsked = LastReady = MadePixels = 0;
            WorkMade = WorkRead = Asked = BusySkips = 0;
            PictureKnown = PictureRead = 0;
        }

        private static void Asking(Entry entry)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            entry.askedAt = now;
            Asked++;
            if (FirstAsked == 0) FirstAsked = now;
        }

        internal static string Folder;

        internal static int ReadyVersion;
        internal static int Generated;
        internal static int Trimmed;
        internal static int FromDisk;

        private static readonly Dictionary<Texture2D, Entry> outlines = new Dictionary<Texture2D, Entry>();
        private static readonly Dictionary<Texture2D, Entry> pairs = new Dictionary<Texture2D, Entry>();
        private static readonly Dictionary<Texture2D, Entry> packedMaps = new Dictionary<Texture2D, Entry>();
        private static readonly Dictionary<Texture2D, Entry> rimOutlines = new Dictionary<Texture2D, Entry>();
        private static readonly Dictionary<Texture2D, Entry> rimPairs = new Dictionary<Texture2D, Entry>();
        private static readonly Dictionary<Texture2D, Entry> rimPackedMaps = new Dictionary<Texture2D, Entry>();
        private static readonly Dictionary<Texture2D, Entry> seamMaps = new Dictionary<Texture2D, Entry>();
        private static readonly HashSet<Material> seamMaterials = new HashSet<Material>();
        private static readonly List<Page> pages = new List<Page>();
        private static PagePacker packer = new PagePacker();
        private static bool pagesRefused;
        private static bool pagesLost;
        internal static bool PagesLost { get { return pagesLost; } }
        private static bool pagesAltered;
        internal static bool PagesAltered { get { return pagesAltered; } }
        internal static int LostVersion;
        internal static int SentAgain;
        internal static bool PretendLost;

        internal static int RimCount { get { return rimOutlines.Count + rimPairs.Count + rimPackedMaps.Count; } }
        internal static int PageCount { get { return pages.Count; } }
        internal static Texture2D PageTexture(int index) { return index >= 0 && index < pages.Count ? pages[index].texture : null; }
        internal static Material PageMaterial(int index) { return index >= 0 && index < pages.Count ? pages[index].material : null; }
        internal static int OnPages, OffPages;
        private static readonly Queue<Entry> queued = new Queue<Entry>();
        private static readonly List<Entry> working = new List<Entry>();
        private static readonly List<KeyValuePair<int, UnityEngine.Object>> retired = new List<KeyValuePair<int, UnityEngine.Object>>();
        private static int writes;

        internal static IEnumerable<Entry> Entries
        {
            get
            {
                foreach (Entry entry in outlines.Values) yield return entry;
                foreach (Entry entry in pairs.Values) yield return entry;
                foreach (Entry entry in packedMaps.Values) yield return entry;
                foreach (Entry entry in rimOutlines.Values) yield return entry;
                foreach (Entry entry in rimPairs.Values) yield return entry;
                foreach (Entry entry in rimPackedMaps.Values) yield return entry;
                foreach (Entry entry in seamMaps.Values) yield return entry;
            }
        }

        internal static Entry GetSeams(Texture2D source)
        {
            Entry entry;
            if (seamMaps.TryGetValue(source, out entry)) return entry;
            entry = new Entry { source = source, layout = AtlasLayout.Single, pixelsPerCell = source.width / (float)FloorSeamGenerator.CellsPerPicture, seams = true, state = State.Queued };
            entry.identity = PictureFacts.Identity(source, out entry.sourcePath);
            seamMaps[source] = entry;
            if (entry.identity == null)
            {
                Late(entry);
                return entry;
            }
            queued.Enqueue(entry);
            return entry;
        }

        private static void Late(Entry entry)
        {
            entry.tried = true;
            entry.plain = true;
            entry.late = true;
            entry.state = State.Ready;
            SeamLate++;
            ReadyVersion++;
        }

        internal static void PrepareSeams(List<Texture2D> pictures)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            PreparedSeen = 0;
            PreparedRead = 0;
            string folder = Folder;
            if (folder == null || pictures == null) return;
            int capMb = CapMb;
            const int most = 16;
            var running = new List<Task<Result>>();
            var lanes = new Task[PrepRule.PlayWorkers];
            var laneScratch = new Scratch[PrepRule.PlayWorkers];
            int lane = 0;
            var spoken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < pictures.Count; i++)
            {
                Texture2D picture = pictures[i];
                if (picture == null) continue;
                try
                {
                    string sourcePath;
                    string identity = PictureFacts.Identity(picture, out sourcePath);
                    if (identity == null) continue;
                    string index = SeamIndex.FileName(SeamId(identity, sourcePath));
                    spoken.Add(index);
                    Task<Result> going;
                    if (preparing.TryGetValue(picture, out going) && !going.IsCompleted) continue;
                    PreparedSeen++;
                    ulong known;
                    bool noSeams;
                    if (SeamIndex.TryRead(Path.Combine(folder, index), out known, out noSeams)
                        && (noSeams || File.Exists(Path.Combine(folder, CacheKey.FileName(known))))) continue;
                    string readPath;
                    Exception why;
                    MapImage image = PixelReader.TryRead(picture, out readPath, out why);
                    if (image == null) continue;
                    PreparedRead++;
                    SeamReads++;
                    float pixelsPerCell = picture.width / (float)FloorSeamGenerator.CellsPerPicture;
                    Task before = lanes[lane];
                    Scratch scratch = laneScratch[lane] ?? (laneScratch[lane] = new Scratch());
                    lent = true;
                    Task<Result> job = before == null
                        ? Task.Run(() => Work(image, AtlasLayout.Single, folder, capMb, pixelsPerCell, false, false, true, identity, sourcePath, false, 0, scratch))
                        : before.ContinueWith(done => Work(image, AtlasLayout.Single, folder, capMb, pixelsPerCell, false, false, true, identity, sourcePath, false, 0, scratch));
                    lanes[lane] = job;
                    lane = (lane + 1) % lanes.Length;
                    preparing[picture] = job;
                    running.Add(job);
                    running.RemoveAll(task => task.IsCompleted);
                    if (running.Count >= most) Task.WaitAny(running.ToArray());
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("[Weathering] Making sure of the map of a floor's picture (" + picture.name + ") failed. That floor keeps the marks it had: " + e,
                        unchecked((int)0x575D4000 ^ (picture.name ?? "").GetHashCode()));
                }
            }
            if (spoken.Count > 0) LetOldFloorsGo(folder, spoken);
            PreparedMs = clock.Elapsed.TotalMilliseconds;
        }

        private const double FloorDaysKept = 30;

        private static void LetOldFloorsGo(string folder, HashSet<string> spoken)
        {
            try
            {
                DateTime now = DateTime.UtcNow;
                var held = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var old = new List<string>();
                foreach (string file in Directory.GetFiles(folder, "*" + SeamIndex.Extension))
                {
                    ulong key;
                    bool plain;
                    bool read = SeamIndex.TryRead(file, out key, out plain);
                    DateTime seen = File.GetLastWriteTimeUtc(file);
                    if (spoken.Contains(Path.GetFileName(file)))
                    {
                        if (read) held.Add(CacheKey.FileName(key));
                        if ((now - seen).TotalDays > 1) File.SetLastWriteTimeUtc(file, now);
                    }
                    else if ((now - seen).TotalDays > FloorDaysKept) old.Add(file);
                    else if (read) held.Add(CacheKey.FileName(key));
                }
                foreach (string file in old)
                {
                    ulong key;
                    bool plain;
                    if (SeamIndex.TryRead(file, out key, out plain) && !held.Contains(CacheKey.FileName(key)))
                    {
                        string map = Path.Combine(folder, CacheKey.FileName(key));
                        if (File.Exists(map)) File.Delete(map);
                    }
                    File.Delete(file);
                }
            }
            catch (Exception e)
            {
                Log.WarningOnce("[Weathering] Could not tidy the stored maps of floors that are no longer in the game: " + e, unchecked((int)0x57580203));
            }
        }

        internal static bool IsSeams(Material material)
        {
            return material != null && seamMaterials.Contains(material);
        }

        internal static Entry GetPacked(Texture2D source, AtlasLayout layout, float pixelsPerCell, bool rimOnly = false)
        {
            bool rim = rimOnly && Tuning.Current.markStyle != 0;
            Dictionary<Texture2D, Entry> kind = rim ? rimPackedMaps : packedMaps;
            Entry entry;
            if (kind.TryGetValue(source, out entry)) return entry;
            entry = new Entry { source = source, layout = layout, pixelsPerCell = pixelsPerCell, packed = true, rim = rim, state = State.Queued };
            Called(entry);
            kind[source] = entry;
            Asking(entry);
            queued.Enqueue(entry);
            return entry;
        }

        private static void Called(Entry entry)
        {
            string path;
            string identity = PictureFacts.Identity(entry.source, out path);
            if (identity == null || string.IsNullOrEmpty(path)) return;
            entry.identity = identity;
            entry.sourcePath = path;
        }

        internal static Entry GetOutline(Texture2D source, AtlasLayout layout, float pixelsPerCell, bool mirrored = false, bool rimOnly = false)
        {
            bool rim = rimOnly && Tuning.Current.markStyle != 0;
            Dictionary<Texture2D, Entry> kind = rim ? (mirrored ? rimPairs : rimOutlines) : mirrored ? pairs : outlines;
            Entry entry;
            if (kind.TryGetValue(source, out entry)) return entry;
            entry = new Entry { source = source, layout = layout, pixelsPerCell = pixelsPerCell, mirrored = mirrored, rim = rim, state = State.Queued };
            Called(entry);
            kind[source] = entry;
            Asking(entry);
            queued.Enqueue(entry);
            return entry;
        }

        internal static int CountOutline(State state)
        {
            int count = 0;
            foreach (Entry entry in Entries) if (entry.state == state) count++;
            return count;
        }

        internal static void Pump()
        {
            long lap = Meter.LapStart();
            RetireDue(RetireMost);

            if (!pagesLost && LostAPage()) GiveUpPages();
            lap = Meter.Lap(Meter.PartRetire, lap);

            Meter.TakeReservation(Meter.ForCache);
            if ((Meter.FrameMs >= BusyFrameMs || Meter.ReservedFor(Meter.ForStill)) && skipped < MaxSkipped + 2)
            {
                if (HasWork())
                {
                    BusySkips++;
                    if (++skipped >= MaxSkipped) Meter.Reserve(Meter.ForCache);
                }
                return;
            }
            skipped = 0;

            if (SparePage())
            {
                Meter.Lap(Meter.PartPage, lap);
                return;
            }
            if (staged.Count > 0)
            {
                bool settled = Settle(staged.Dequeue());
                lap = Meter.Lap(Meter.PartSettle, lap);
                if (settled) return;
            }
            if (LinkTiles.ReadOne())
            {
                if (!LinkTiles.Pending) ReadyVersion++;
                Meter.Lap(Meter.PartRead, lap);
                return;
            }

            int load = 0;
            while (fresh.Count > 0)
            {
                Fresh piece = fresh.Peek();
                int weight = piece.width * piece.height / 2;
                if (load > 0 && load + weight > FramePixels) break;
                fresh.Dequeue();
                if (piece.pixels != null)
                {
                    if (piece.entry.source == null) Retire(piece.map);
                    else
                    {
                        piece.map.SetPixels32(piece.pixels);
                        piece.pixels = null;
                        fresh.Enqueue(piece);
                    }
                    load = FramePixels;
                    break;
                }
                Upload(piece);
                load += weight;
            }
            lap = Meter.Lap(Meter.PartApply, lap);
            for (int i = 0; i < working.Count;)
            {
                Entry entry = working[i];
                if (!entry.job.IsCompleted)
                {
                    i++;
                    continue;
                }
                int weight = Pixels(entry) / 2;
                if (load > 0 && load + weight > FramePixels) break;
                if (weight * 2 > LargePixels && Meter.FrameMs >= QuietFrameMs && largeWaits < MaxSkipped)
                {
                    largeWaits++;
                    Meter.Reserve(Meter.ForCache);
                    break;
                }
                if (weight * 2 > LargePixels) largeWaits = 0;
                working.RemoveAt(i);
                Finish(entry);
                load += weight;
            }
            lap = Meter.Lap(Meter.PartUpload, lap);
            while (working.Count < maxWorking && queued.Count > 0)
            {
                Entry next = queued.Peek();
                int weight = next.seams || Knowable(next) ? 0 : Pixels(next);
                if (load > 0 && load + weight > FramePixels) break;
                Start(queued.Dequeue());
                load += weight;
            }
            if (lent && working.Count == 0 && queued.Count == 0 && fresh.Count == 0 && staged.Count == 0 && !Preparing()) LetGo();
            Meter.Lap(Meter.PartRead, lap);
        }

        private static void RetireDue(int most)
        {
            int frame = Time.frameCount;
            int done = 0;
            for (int i = retired.Count - 1; i >= 0 && done < most; i--)
            {
                if (frame - retired[i].Key < RetireFrames) continue;
                if (retired[i].Value != null) UnityEngine.Object.Destroy(retired[i].Value);
                retired.RemoveAt(i);
                done++;
            }
        }

        internal static bool Drain(double ms, int workers)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            maxWorking = Math.Max(PrepRule.PlayWorkers, workers);
            long lap = Meter.LapStart();
            RetireDue(int.MaxValue);
            lap = Meter.Lap(Meter.PartRetire, lap);
            if (!pagesLost && LostAPage()) GiveUpPages();
            SettleStaged();
            lap = Meter.Lap(Meter.PartSettle, lap);
            while (clock.Elapsed.TotalMilliseconds < ms)
            {
                bool did = SparePage();
                lap = Meter.Lap(Meter.PartPage, lap);
                while (LinkTiles.ReadOne())
                {
                    if (!LinkTiles.Pending) ReadyVersion++;
                    did = true;
                }
                lap = Meter.Lap(Meter.PartRead, lap);
                for (int i = 0; i < working.Count;)
                {
                    Entry entry = working[i];
                    if (!entry.job.IsCompleted)
                    {
                        i++;
                        continue;
                    }
                    working.RemoveAt(i);
                    Finish(entry);
                    did = true;
                }
                lap = Meter.Lap(Meter.PartUpload, lap);
                while (fresh.Count > 0 && clock.Elapsed.TotalMilliseconds < ms)
                {
                    Fresh piece = fresh.Dequeue();
                    if (piece.pixels != null)
                    {
                        if (piece.entry.source == null)
                        {
                            Retire(piece.map);
                            continue;
                        }
                        piece.map.SetPixels32(piece.pixels);
                        piece.pixels = null;
                    }
                    Upload(piece);
                    did = true;
                }
                lap = Meter.Lap(Meter.PartApply, lap);
                while (working.Count < maxWorking && queued.Count > 0 && clock.Elapsed.TotalMilliseconds < ms)
                {
                    Start(queued.Dequeue());
                    did = true;
                }
                lap = Meter.Lap(Meter.PartRead, lap);
                if (did) continue;
                if (working.Count == 0) break;
                var jobs = new Task[working.Count];
                for (int i = 0; i < jobs.Length; i++) jobs[i] = working[i].job;
                int left = (int)Math.Ceiling(ms - clock.Elapsed.TotalMilliseconds);
                if (left <= 0 || Task.WaitAny(jobs, left) < 0) break;
                lap = Meter.LapStart();
            }
            SettleStaged();
            Meter.Lap(Meter.PartSettle, lap);
            return Left > 0 || LinkTiles.Pending;
        }

        private static void SettleStaged()
        {
            for (int n = staged.Count; n > 0; n--) Settle(staged.Dequeue());
        }

        internal static int Left
        {
            get { return queued.Count + working.Count + fresh.Count + staged.Count; }
        }

        internal static void EndDrain()
        {
            maxWorking = PrepRule.PlayWorkers;
            lock (scratches)
                while (scratches.Count > maxWorking) scratches.Pop();
            if (lent && working.Count == 0 && queued.Count == 0 && fresh.Count == 0 && staged.Count == 0 && !Preparing()) LetGo();
        }

        private static bool Preparing()
        {
            foreach (Task<Result> job in preparing.Values) if (!job.IsCompleted) return true;
            return false;
        }

        private static void LetGo()
        {
            lock (scratches) scratches.Clear();
            PixelBuffers.Drop();
            lent = false;
        }

        private static Scratch TakeScratch()
        {
            lock (scratches) return scratches.Count > 0 ? scratches.Pop() : new Scratch();
        }

        private static void GiveScratch(Scratch scratch)
        {
            if (scratch.Held > MostScratch) return;
            lock (scratches)
                if (scratches.Count < maxWorking) scratches.Push(scratch);
        }

        private static int Pixels(Entry entry)
        {
            Texture2D source = entry.source;
            return source != null ? source.width * source.height : 0;
        }

        private static bool HasWork()
        {
            if (staged.Count > 0 || fresh.Count > 0 || LinkTiles.Pending) return true;
            if (queued.Count > 0 && working.Count < maxWorking) return true;
            for (int i = 0; i < working.Count; i++)
                if (working[i].job.IsCompleted) return true;
            return false;
        }

        private static void Start(Entry entry)
        {
            if (entry.source == null || OverlayMaterials.OutlineShader == null)
            {
                entry.state = State.Failed;
                return;
            }
            if (entry.seams)
            {
                string called = entry.identity, file = entry.sourcePath, where = Folder;
                Task<Result> made;
                entry.state = State.Working;
                entry.job = preparing.TryGetValue(entry.source, out made) && !made.IsCompleted
                    ? made.ContinueWith(done => Known(called, file, where))
                    : Task.Run(() => Known(called, file, where));
                working.Add(entry);
                return;
            }
            if (Knowable(entry))
            {
                string called = entry.identity, file = entry.sourcePath, where = Folder;
                AtlasLayout shape = entry.layout;
                float size = entry.pixelsPerCell;
                bool pair = entry.mirrored, padded = entry.packed;
                int style = entry.rim ? 0 : Tuning.Current.markStyle;
                entry.state = State.Working;
                entry.job = Task.Run(() => KnownPicture(called, file, where, shape, size, pair, padded, style));
                working.Add(entry);
                return;
            }
            Exception why;
            MapImage image = PixelReader.TryRead(entry.source, out entry.readPath, out why);
            if (image == null)
            {
                entry.state = State.Failed;
                Log.WarningOnce("[Weathering] Could not read the pixels of " + entry.source.name + ". Things using it get no weathering."
                    + (why != null ? " " + why : " (No way of reading them threw: too large, or not kept on the CPU.)"),
                    unchecked((int)0x57580100 ^ entry.source.name.GetHashCode()));
                return;
            }
            if (entry.askedAt != 0) WaitTicks += System.Diagnostics.Stopwatch.GetTimestamp() - entry.askedAt;
            AtlasLayout layout = entry.layout;
            string folder = Folder;
            int capMb = CapMb;
            float pixelsPerCell = entry.pixelsPerCell;
            bool mirrored = entry.mirrored;
            bool border = entry.packed;
            bool seams = entry.seams;
            string identity = entry.identity, sourcePath = entry.sourcePath;
            int marks = seams || entry.rim ? 0 : Tuning.Current.markStyle;
            entry.state = State.Working;
            lent = true;
            entry.job = Task.Run(() =>
            {
                Scratch scratch = TakeScratch();
                try
                {
                    return Work(image, layout, folder, capMb, pixelsPerCell, mirrored, border, seams, identity, sourcePath, true, marks, scratch);
                }
                finally
                {
                    GiveScratch(scratch);
                }
            });
            working.Add(entry);
        }

        private static bool Knowable(Entry entry)
        {
            return !entry.seams && !entry.tried && entry.identity != null && Folder != null;
        }

        private static ulong PictureId(string identity, string sourcePath, AtlasLayout layout, float pixelsPerCell, bool mirrored, int marks)
        {
            if (string.IsNullOrEmpty(sourcePath)) return 0;
            string stamp = "";
            if (File.Exists(sourcePath))
            {
                var info = new FileInfo(sourcePath);
                stamp = "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
            }
            return CacheKey.OfOutlineSource(identity + stamp, layout, pixelsPerCell, mirrored, marks);
        }

        private static Result KnownPicture(string identity, string sourcePath, string folder, AtlasLayout layout, float pixelsPerCell, bool mirrored,
            bool border, int marks)
        {
            var result = new Result { needSource = true };
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            string index = null;
            try
            {
                ulong id = PictureId(identity, sourcePath, layout, pixelsPerCell, mirrored, marks);
                if (id == 0) return result;
                index = Path.Combine(folder, SeamIndex.PictureFileName(id));
                ulong key;
                bool plain;
                if (!SeamIndex.TryRead(index, out key, out plain)) return result;
                string path = Path.Combine(folder, CacheKey.FileName(key));
                MapImage map;
                bool found = CacheFile.TryRead(path, key, out map, out result.cacheError);
                System.Threading.Interlocked.Add(ref WorkDiskTicks, System.Diagnostics.Stopwatch.GetTimestamp() - began);
                if (!found)
                {
                    File.Delete(index);
                    return result;
                }
                System.Threading.Interlocked.Increment(ref WorkRead);
                InUse(path);
                try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); } catch (Exception e) { result.cacheError = e; }
                result.fromDisk = true;
                if (!layout.IsAtlas && !mirrored) result.foot = FootProfile.Of(map);
                Keep(result, map, border, false);
                result.needSource = false;
            }
            catch (Exception e)
            {
                result.cacheError = e;
                result.pixels = null;
                result.needSource = true;
                try { if (index != null) File.Delete(index); }
                catch (Exception)
                {
                }
            }
            finally
            {
                result.doneAt = System.Diagnostics.Stopwatch.GetTimestamp();
                System.Threading.Interlocked.Add(ref WorkTicks, result.doneAt - began);
            }
            return result;
        }

        private static void Keep(Result result, MapImage map, bool border, bool seams)
        {
            byte[] rgba = map.Rgba;
            int wide = map.Width, high = map.Height;
            if (border)
            {
                rgba = PagePacker.Pad(map.Rgba, map.Width, map.Height, out wide, out high);
                result.innerWidth = map.Width;
                result.innerHeight = map.Height;
            }
            result.pixels = ToPixels(rgba);
            if (seams && !result.plain) result.mips = Levels(rgba, wide, high);
            result.width = wide;
            result.height = high;
        }

        private static ulong SeamId(string identity, string sourcePath)
        {
            string stamp = "";
            try
            {
                if (!string.IsNullOrEmpty(sourcePath) && File.Exists(sourcePath))
                {
                    var info = new FileInfo(sourcePath);
                    stamp = "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
                }
            }
            catch (Exception)
            {
            }
            return CacheKey.OfSeamSource(identity + stamp);
        }

        private static Result Known(string identity, string sourcePath, string folder)
        {
            var result = new Result { needSource = true };
            try
            {
                if (folder == null) return result;
                ulong key;
                bool plain;
                if (!SeamIndex.TryRead(Path.Combine(folder, SeamIndex.FileName(SeamId(identity, sourcePath))), out key, out plain)) return result;
                if (plain)
                {
                    result.plain = true;
                    result.fromDisk = true;
                    result.pixels = NoPixels;
                    result.needSource = false;
                    return result;
                }
                string path = Path.Combine(folder, CacheKey.FileName(key));
                MapImage map;
                if (!CacheFile.TryRead(path, key, out map, out result.cacheError))
                {
                    File.Delete(Path.Combine(folder, SeamIndex.FileName(SeamId(identity, sourcePath))));
                    return result;
                }
                try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); } catch (Exception e) { result.cacheError = e; }
                result.pixels = ToPixels(map.Rgba);
                result.mips = Levels(map.Rgba, map.Width, map.Height);
                result.width = map.Width;
                result.height = map.Height;
                result.fromDisk = true;
                result.needSource = false;
            }
            catch (Exception e)
            {
                result.cacheError = e;
                result.pixels = null;
                result.needSource = true;
            }
            return result;
        }

        private static Color32[] ToPixels(byte[] rgba)
        {
            var pixels = new Color32[rgba.Length / 4];
            for (int i = 0; i < pixels.Length; i++)
            {
                int o = i * 4;
                pixels[i] = new Color32(rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]);
            }
            return pixels;
        }

        private static Color32[][] Levels(byte[] rgba, int width, int height)
        {
            byte[][] levels = MipLevels.Build(rgba, width, height);
            var pixels = new Color32[levels.Length][];
            for (int i = 0; i < levels.Length; i++) pixels[i] = ToPixels(levels[i]);
            return pixels;
        }

        private static Result Work(MapImage source, AtlasLayout layout, string folder, int capMb, float pixelsPerCell, bool mirrored, bool border, bool seams,
            string identity, string sourcePath, bool keep, int marks = 0, Scratch scratch = null)
        {
            var result = new Result();
            Scratch.Use(scratch);
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                ulong key = seams ? CacheKey.OfSeams(source) : CacheKey.OfOutline(source, layout, pixelsPerCell, mirrored, marks);
                string path = folder != null ? Path.Combine(folder, CacheKey.FileName(key)) : null;
                MapImage map = null;
                long lap = System.Diagnostics.Stopwatch.GetTimestamp();
                bool found = path != null && CacheFile.TryRead(path, key, out map, out result.cacheError);
                System.Threading.Interlocked.Add(ref WorkDiskTicks, System.Diagnostics.Stopwatch.GetTimestamp() - lap);
                if (found)
                {
                    System.Threading.Interlocked.Increment(ref WorkRead);
                    result.fromDisk = true;
                    InUse(path);
                    try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); } catch (Exception e) { result.cacheError = e; }
                }
                else
                {
                    bool any;
                    lap = System.Diagnostics.Stopwatch.GetTimestamp();
                    map = seams ? FloorSeamGenerator.Generate(source, out any) : OutlineMapGenerator.Generate(source, layout, pixelsPerCell, mirrored, 1f, marks);
                    System.Threading.Interlocked.Add(ref WorkMakeTicks, System.Diagnostics.Stopwatch.GetTimestamp() - lap);
                    System.Threading.Interlocked.Increment(ref WorkMade);
                    System.Threading.Interlocked.Add(ref MadePixels, (long)source.Width * source.Height);
                    if (path != null)
                    {
                        try
                        {
                            CacheFile.Write(path, key, map);
                            InUse(path);
                            if (System.Threading.Interlocked.Increment(ref writes) % TrimEveryWrites == 1) Trim(folder, capMb);
                        }
                        catch (Exception e) { result.cacheError = e; }
                    }
                }

                if (seams)
                {
                    result.plain = !FloorSeamGenerator.HasSeams(map);
                    if (identity != null && folder != null)
                    {
                        try { SeamIndex.Write(Path.Combine(folder, SeamIndex.FileName(SeamId(identity, sourcePath))), key, result.plain); }
                        catch (Exception e) { result.cacheError = e; }
                    }
                }
                else
                {
                    if (!layout.IsAtlas && !mirrored) result.foot = FootProfile.Of(map);
                    if (identity != null && folder != null && path != null && File.Exists(path))
                    {
                        try
                        {
                            ulong id = PictureId(identity, sourcePath, layout, pixelsPerCell, mirrored, marks);
                            if (id != 0) SeamIndex.Write(Path.Combine(folder, SeamIndex.PictureFileName(id)), key, false);
                        }
                        catch (Exception e) { result.cacheError = e; }
                    }
                }

                if (!keep) return result;
                Keep(result, map, border, seams);
            }
            catch (Exception e)
            {
                result.error = e;
            }
            finally
            {
                Scratch.Use(null);
                PixelBuffers.Give(source.Rgba);
                result.doneAt = System.Diagnostics.Stopwatch.GetTimestamp();
                System.Threading.Interlocked.Add(ref WorkTicks, result.doneAt - began);
            }
            return result;
        }

        private static void Finish(Entry entry)
        {
            Result result = entry.job.IsFaulted ? new Result { error = entry.job.Exception } : entry.job.Result;
            entry.job = null;
            if (result.doneAt != 0) LagTicks += System.Diagnostics.Stopwatch.GetTimestamp() - result.doneAt;
            if (result.cacheError != null)
                Log.WarningOnce("[Weathering] The disk cache of weathering maps could not be read or written. Maps are made again instead: " + result.cacheError,
                    unchecked((int)0x57580201));
            if (!entry.seams && !entry.tried && entry.identity != null)
            {
                entry.tried = true;
                if (result.error != null || result.needSource)
                {
                    PictureRead++;
                    entry.state = State.Queued;
                    queued.Enqueue(entry);
                    return;
                }
                PictureKnown++;
            }
            if (entry.seams && !entry.tried)
            {
                if (result.error != null || result.needSource)
                {
                    Late(entry);
                    return;
                }
                entry.tried = true;
                SeamKnown++;
            }
            if (result.error != null || result.pixels == null)
            {
                entry.state = State.Failed;
                Log.ErrorOnce("[Weathering] Making the weathering map of " + (entry.source != null ? entry.source.name : "?") + " failed: " + result.error,
                    unchecked((int)0x57580200));
                return;
            }
            if (entry.source == null)
            {
                entry.state = State.Failed;
                return;
            }

            entry.foot = result.foot;
            if (entry.seams && result.plain)
            {
                entry.plain = true;
                entry.fromDisk = result.fromDisk;
                entry.state = State.Ready;
                if (result.fromDisk) FromDisk++; else Generated++;
                ReadyVersion++;
                return;
            }
            var map = new Texture2D(result.width, result.height, TextureFormat.RGBA32, true, true);
            map.name = "WeatheringMap_" + entry.source.name;
            if (entry.seams) map.wrapMode = TextureWrapMode.Repeat;
            bool large = result.width * result.height > LargePixels;
            if (!large) map.SetPixels32(result.pixels);
            fresh.Enqueue(new Fresh { entry = entry, map = map, width = result.width, height = result.height,
                innerWidth = result.innerWidth, innerHeight = result.innerHeight, fromDisk = result.fromDisk, mips = result.mips,
                pixels = large ? result.pixels : null });
        }

        private static void Upload(Fresh piece)
        {
            Entry entry = piece.entry;
            if (entry.source == null)
            {
                Retire(piece.map);
                return;
            }
            if (piece.mips != null && piece.map.mipmapCount == piece.mips.Length + 1)
            {
                for (int i = 0; i < piece.mips.Length; i++) piece.map.SetPixels32(piece.mips[i], i + 1);
                piece.map.Apply(false, false);
            }
            else piece.map.Apply(true, false);
            if (entry.packed)
            {
                staged.Enqueue(new Staged { entry = entry, map = piece.map, width = piece.width, height = piece.height,
                    innerWidth = piece.innerWidth, innerHeight = piece.innerHeight, fromDisk = piece.fromDisk });
                return;
            }
            Own(entry, piece.map, piece.fromDisk);
        }

        private static void Own(Entry entry, Texture2D map, bool fromDisk)
        {
            Material material = OverlayMaterials.CreateOutline(map, entry.source.name,
                entry.seams ? OverlayMaterials.FloorQueue : entry.packed ? OverlayMaterials.PageQueue : 0);
            if (material == null)
            {
                UnityEngine.Object.Destroy(map);
                entry.state = State.Failed;
                return;
            }
            entry.map = map;
            entry.material = material;
            if (entry.seams) seamMaterials.Add(material);
            else entry.over = OverlayMaterials.CreateOutline(map, entry.source.name, OverlayMaterials.RealtimeQueue);
            entry.fromDisk = fromDisk;
            entry.state = State.Ready;
            if (fromDisk) FromDisk++; else Generated++;
            ReadyVersion++;
            LastReady = System.Diagnostics.Stopwatch.GetTimestamp();
        }

        private static bool Settle(Staged piece)
        {
            Entry entry = piece.entry;
            if (entry.source == null)
            {
                Retire(piece.map);
                return true;
            }
            bool resident = TextureFacts.OnGpu(piece.map);
            if (!resident)
            {
                piece.map.EnsureGpuResident();
                resident = TextureFacts.OnGpu(piece.map);
            }
            else if (TextureFacts.UploadLost(piece.map))
            {
                piece.map.EvictGpuResource();
                piece.map.EnsureGpuResident();
                SentAgain++;
                resident = false;
            }
            if (!resident && piece.waited < MostWaited)
            {
                if (piece.waited == 0) NotYetOnGpu++;
                piece.waited++;
                staged.Enqueue(piece);
                return false;
            }
            int page = 0, x = 0, y = 0;
            if (resident && OntoPage(piece.map, piece.width, piece.height, out page, out x, out y))
            {
                Retire(piece.map);
                entry.onPage = true;
                entry.material = pages[page].material;
                entry.uMin = (x + PagePacker.Border) / (float)PagePacker.PageSize;
                entry.vMin = (y + PagePacker.Border) / (float)PagePacker.PageSize;
                entry.uSize = piece.innerWidth / (float)PagePacker.PageSize;
                entry.vSize = piece.innerHeight / (float)PagePacker.PageSize;
                entry.fromDisk = piece.fromDisk;
                entry.state = State.Ready;
                OnPages++;
                if (piece.fromDisk) FromDisk++; else Generated++;
                ReadyVersion++;
                LastReady = System.Diagnostics.Stopwatch.GetTimestamp();
                return true;
            }
            entry.uMin = PagePacker.Border / (float)piece.width;
            entry.vMin = PagePacker.Border / (float)piece.height;
            entry.uSize = piece.innerWidth / (float)piece.width;
            entry.vSize = piece.innerHeight / (float)piece.height;
            OffPages++;
            Own(entry, piece.map, piece.fromDisk);
            return true;
        }

        private static bool MakePage()
        {
            var texture = new Texture2D(PagePacker.PageSize, PagePacker.PageSize, TextureFormat.RGBA32, PagePacker.MipLevels, true, true);
            texture.name = "WeatheringPage_" + pages.Count;
            Material material = OverlayMaterials.CreateOutline(texture, texture.name, OverlayMaterials.PageQueue);
            if (material == null)
            {
                UnityEngine.Object.Destroy(texture);
                pagesRefused = true;
                return false;
            }
            pages.Add(new Page { texture = texture, material = material });
            return true;
        }

        internal static void Prepare()
        {
            if (pagesRefused || pagesLost || pages.Count > 0 || OverlayMaterials.OutlineShader == null) return;
            try
            {
                MakePage();
            }
            catch (Exception e)
            {
                pagesRefused = true;
                Log.Warning("[Weathering] The mod's shared texture for weathering maps could not be made. Maps keep textures of their own (more draw calls, nothing else changes): " + e);
            }
        }

        private static bool SparePage()
        {
            if (pagesRefused || pagesLost || (packedMaps.Count == 0 && rimPackedMaps.Count == 0)) return false;
            int wanted = packer.Pages == 0 ? 1 : packer.RoomLeft ? packer.Pages : packer.Pages + 1;
            if (pages.Count >= wanted) return false;
            try
            {
                return MakePage();
            }
            catch (Exception e)
            {
                pagesRefused = true;
                Log.Warning("[Weathering] The mod's shared texture for weathering maps could not be made. Maps keep textures of their own (more draw calls, nothing else changes): " + e);
                return false;
            }
        }

        private static bool OntoPage(Texture2D map, int width, int height, out int page, out int x, out int y)
        {
            page = 0;
            x = 0;
            y = 0;
            if (pagesRefused || pagesLost || pagesAltered || width > PagePacker.LargestPiece || height > PagePacker.LargestPiece) return false;
            try
            {
                packer.Place(width, height, out page, out x, out y);
                while (pages.Count <= page)
                    if (!MakePage()) return false;
                Texture2D target = pages[page].texture;
                if (!TextureFacts.TakesCopies(target)) return false;
                if (!TextureFacts.CopiesAsIs(map, target, PagePacker.MipLevels))
                {
                    Waylith.Rendering.GpuTextureAllocation mapGpu = TextureFacts.GpuOf(map), pageGpu = TextureFacts.GpuOf(target);
                    if ((object)mapGpu != null && (object)pageGpu != null
                        && !TextureFacts.AsMade(pageGpu, TextureFacts.FormatOf(mapGpu), PagePacker.MipLevels)) pagesAltered = true;
                    return false;
                }
                for (int mip = 0; mip < PagePacker.MipLevels; mip++)
                    Graphics.CopyTexture(map, 0, mip, 0, 0, width >> mip, height >> mip, target, 0, mip, x >> mip, y >> mip);
                Page onto = pages[page];
                if (!onto.written)
                {
                    onto.gpu = TextureFacts.GpuOf(target);
                    onto.format = TextureFacts.FormatOf(onto.gpu);
                }
                onto.written = true;
                return true;
            }
            catch (Exception e)
            {
                pagesRefused = true;
                Log.Warning("[Weathering] The mod's shared texture for weathering maps could not be made or written. Maps keep textures of their own from here on (more draw calls, nothing else changes): " + e);
                return false;
            }
        }

        private static bool LostAPage()
        {
            for (int i = 0; i < pages.Count; i++)
            {
                Page page = pages[i];
                if (!page.written) continue;
                if (PretendLost || !TextureFacts.OnGpu(page.texture) || TextureFacts.UploadLost(page.texture)) return true;
                Waylith.Rendering.GpuTextureAllocation now = TextureFacts.GpuOf(page.texture);
                if ((object)now == (object)page.gpu) continue;
                if (!TextureFacts.AsMade(now, page.format, PagePacker.MipLevels))
                {
                    pagesAltered = true;
                    return true;
                }
                page.gpu = now;
            }
            return pagesAltered;
        }

        private static void GiveUpPages()
        {
            pagesLost = true;
            PretendLost = false;
            int again = TakeOffPages(packedMaps) + TakeOffPages(rimPackedMaps);
            OnPages = 0;
            LostVersion++;
            ReadyVersion++;
            if (pagesAltered)
                Log.Warning("[Weathering] The mod's shared texture for weathering maps was put into another format on the GPU (as mods that compress textures to save graphics memory do), and copying onto it could lose the graphics device. "
                    + again + " maps are made again and keep textures of their own until the game is closed (more draw calls, nothing else changes).");
            else
                Log.Warning("[Weathering] The engine lost what was sent to the mod's shared texture for weathering maps (an upload that failed, as happens when graphics memory runs short). "
                    + again + " maps are made again and keep textures of their own until the game is closed (more draw calls, nothing else changes).");
        }

        private static int TakeOffPages(Dictionary<Texture2D, Entry> kind)
        {
            var gone = new List<Texture2D>();
            foreach (KeyValuePair<Texture2D, Entry> pair in kind)
                if (pair.Value.onPage) gone.Add(pair.Key);
            for (int i = 0; i < gone.Count; i++)
            {
                kind[gone[i]].source = null;
                kind.Remove(gone[i]);
            }
            return gone.Count;
        }

        internal static void Retire(UnityEngine.Object item)
        {
            if (item != null) retired.Add(new KeyValuePair<int, UnityEngine.Object>(Time.frameCount, item));
        }

        internal static void Clear(bool deleteFiles, bool floorsToo = false)
        {
            Drop(outlines);
            Drop(pairs);
            Drop(packedMaps);
            Drop(rimOutlines);
            Drop(rimPairs);
            Drop(rimPackedMaps);
            Drop(seamMaps);
            seamMaterials.Clear();
            if (deleteFiles && floorsToo) preparing.Clear();
            while (staged.Count > 0) Retire(staged.Dequeue().map);
            while (fresh.Count > 0) Retire(fresh.Dequeue().map);
            packer = new PagePacker();
            pagesRefused = false;
            OnPages = 0;
            OffPages = 0;
            NotYetOnGpu = 0;
            queued.Clear();
            working.Clear();
            ReadyVersion++;
            if (deleteFiles) DeleteFiles(Folder, floorsToo);
        }

        private static void Drop(Dictionary<Texture2D, Entry> kind)
        {
            foreach (Entry entry in kind.Values)
            {
                if (entry.material != null && !entry.onPage)
                {
                    OverlayMaterials.Forget(entry.material);
                    Retire(entry.material);
                }
                if (entry.over != null)
                {
                    OverlayMaterials.Forget(entry.over);
                    Retire(entry.over);
                }
                Retire(entry.map);
                entry.source = null;
            }
            kind.Clear();
        }

        internal static long DiskBytes()
        {
            long total = 0;
            try
            {
                if (Folder != null && Directory.Exists(Folder))
                    foreach (string file in Directory.GetFiles(Folder, "*" + CacheFile.Extension)) total += new FileInfo(file).Length;
            }
            catch (Exception)
            {
            }
            return total;
        }

        private static void DeleteFiles(string folder, bool floorsToo)
        {
            try
            {
                if (folder == null || !Directory.Exists(folder)) return;
                string[] files = Directory.GetFiles(folder);
                bool making = Preparing();
                HashSet<string> stay = null;
                if (!floorsToo)
                {
                    stay = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    stay.Add(CacheKey.FileName(CacheKey.OfWallBands()));
                    stay.Add(CacheKey.FileName(CacheKey.OfFloorPlain()));
                    for (int g = 0; g < IvyLeafGenerator.Grids; g++) stay.Add(CacheKey.FileName(CacheKey.OfIvyLeaves(g)));
                    foreach (string file in files)
                    {
                        ulong key;
                        bool plain;
                        if (file.EndsWith(SeamIndex.Extension, StringComparison.OrdinalIgnoreCase) && SeamIndex.TryRead(file, out key, out plain))
                            stay.Add(CacheKey.FileName(key));
                    }
                }
                foreach (string file in files)
                {
                    if (file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    {
                        if (floorsToo || !making) File.Delete(file);
                    }
                    else if (file.EndsWith(SeamIndex.Extension, StringComparison.OrdinalIgnoreCase))
                    {
                        if (floorsToo) File.Delete(file);
                    }
                    else if (file.EndsWith(SeamIndex.PictureExtension, StringComparison.OrdinalIgnoreCase))
                    {
                        File.Delete(file);
                    }
                    else if (file.EndsWith(CacheFile.Extension, StringComparison.OrdinalIgnoreCase))
                    {
                        if (stay == null || !stay.Contains(Path.GetFileName(file))) File.Delete(file);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warning("[Weathering] Could not clear the cache folder: " + e);
            }
        }

        internal static void TrimNow(int capMb, out int before, out int after)
        {
            before = after = 0;
            string folder = Folder;
            if (folder == null || !Directory.Exists(folder)) return;
            before = Directory.GetFiles(folder, "*" + CacheFile.Extension).Length;
            Trim(folder, capMb);
            after = Directory.GetFiles(folder, "*" + CacheFile.Extension).Length;
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> inUse =
            new System.Collections.Concurrent.ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        private static void InUse(string path)
        {
            inUse.TryAdd(Path.GetFileName(path), 0);
        }

        internal static long ThingBytes()
        {
            string folder = Folder;
            if (folder == null || !Directory.Exists(folder)) return 0;
            HashSet<string> stay = Staying(folder);
            long bytes = 0;
            foreach (string file in Directory.GetFiles(folder, "*" + CacheFile.Extension))
                if (!stay.Contains(Path.GetFileName(file))) bytes += new FileInfo(file).Length;
            return bytes;
        }

        private static void Trim(string folder, int capMb)
        {
            HashSet<string> stay = Staying(folder);
            var files = new List<LruPolicy.Entry>();
            foreach (string file in Directory.GetFiles(folder, "*" + CacheFile.Extension))
            {
                string name = Path.GetFileName(file);
                if (stay.Contains(name) || inUse.ContainsKey(name)) continue;
                var info = new FileInfo(file);
                files.Add(new LruPolicy.Entry { path = file, bytes = info.Length, lastUseTicks = info.LastWriteTimeUtc.Ticks });
            }
            HashSet<string> gone = null;
            foreach (string file in LruPolicy.ToDelete(files, Math.Max(1, capMb) * 1024L * 1024L))
            {
                File.Delete(file);
                System.Threading.Interlocked.Increment(ref Trimmed);
                if (gone == null) gone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                gone.Add(Path.GetFileName(file));
            }
            if (gone == null) return;
            foreach (string file in Directory.GetFiles(folder, "*" + SeamIndex.PictureExtension))
            {
                ulong key;
                bool plain;
                if (!SeamIndex.TryRead(file, out key, out plain) || gone.Contains(CacheKey.FileName(key))) File.Delete(file);
            }
        }

        private static HashSet<string> Staying(string folder)
        {
            var stay = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            stay.Add(CacheKey.FileName(CacheKey.OfWallBands()));
            stay.Add(CacheKey.FileName(CacheKey.OfFloorPlain()));
            for (int g = 0; g < IvyLeafGenerator.Grids; g++) stay.Add(CacheKey.FileName(CacheKey.OfIvyLeaves(g)));
            foreach (string file in Directory.GetFiles(folder, "*" + SeamIndex.Extension))
            {
                ulong key;
                bool plain;
                if (SeamIndex.TryRead(file, out key, out plain)) stay.Add(CacheKey.FileName(key));
            }
            return stay;
        }
    }
}
