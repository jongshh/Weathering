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
        private const int MostWaited = 240;
        internal static int NotYetOnGpu;

        private sealed class Page
        {
            public Texture2D texture;
            public Material material;
        }

        internal sealed class Result
        {
            public Color32[] pixels;
            public int width;
            public int height;
            public int innerWidth;
            public int innerHeight;
            public bool fromDisk;
            public Exception error;
            public Exception cacheError;
        }

        private const int MaxWorking = 2;
        private const int RetireFrames = 4;
        private const double BusyFrameMs = 0.6;
        private const int MaxSkipped = 8;
        private static int skipped;
        private const int TrimEveryWrites = 32;

        internal static string Folder;

        internal static int ReadyVersion;
        internal static int Generated;
        internal static int FromDisk;

        private static readonly Dictionary<Texture2D, Entry> outlines = new Dictionary<Texture2D, Entry>();
        private static readonly Dictionary<Texture2D, Entry> pairs = new Dictionary<Texture2D, Entry>();
        private static readonly Dictionary<Texture2D, Entry> packedMaps = new Dictionary<Texture2D, Entry>();
        private static readonly List<Page> pages = new List<Page>();
        private static PagePacker packer = new PagePacker();
        private static bool pagesRefused;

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
            }
        }

        internal static Entry GetPacked(Texture2D source, AtlasLayout layout, float pixelsPerCell)
        {
            Entry entry;
            if (packedMaps.TryGetValue(source, out entry)) return entry;
            entry = new Entry { source = source, layout = layout, pixelsPerCell = pixelsPerCell, packed = true, state = State.Queued };
            packedMaps[source] = entry;
            queued.Enqueue(entry);
            return entry;
        }

        internal static Entry GetOutline(Texture2D source, AtlasLayout layout, float pixelsPerCell, bool mirrored = false)
        {
            Dictionary<Texture2D, Entry> kind = mirrored ? pairs : outlines;
            Entry entry;
            if (kind.TryGetValue(source, out entry)) return entry;
            entry = new Entry { source = source, layout = layout, pixelsPerCell = pixelsPerCell, mirrored = mirrored, state = State.Queued };
            kind[source] = entry;
            queued.Enqueue(entry);
            return entry;
        }

        internal static int CountOutline(State state)
        {
            int count = 0;
            foreach (Entry entry in outlines.Values) if (entry.state == state) count++;
            foreach (Entry entry in pairs.Values) if (entry.state == state) count++;
            foreach (Entry entry in packedMaps.Values) if (entry.state == state) count++;
            return count;
        }

        internal static void Pump()
        {
            int frame = Time.frameCount;
            for (int i = retired.Count - 1; i >= 0; i--)
            {
                if (frame - retired[i].Key < RetireFrames) continue;
                if (retired[i].Value != null) UnityEngine.Object.Destroy(retired[i].Value);
                retired.RemoveAt(i);
            }

            if (Meter.FrameMs >= BusyFrameMs && skipped < MaxSkipped)
            {
                skipped++;
                return;
            }
            skipped = 0;

            if (SparePage()) return;
            if (staged.Count > 0 && Settle(staged.Dequeue())) return;

            for (int i = 0; i < working.Count; i++)
            {
                Entry entry = working[i];
                if (!entry.job.IsCompleted) continue;
                working.RemoveAt(i);
                Finish(entry);
                break;
            }

            if (LinkTiles.ReadOne())
            {
                if (!LinkTiles.Pending) ReadyVersion++;
                return;
            }
            if (working.Count < MaxWorking && queued.Count > 0) Start(queued.Dequeue());
        }

        private static void Start(Entry entry)
        {
            if (entry.source == null || OverlayMaterials.OutlineShader == null)
            {
                entry.state = State.Failed;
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
            AtlasLayout layout = entry.layout;
            string folder = Folder;
            int capMb = Tuning.Current.cacheCapMb;
            float pixelsPerCell = entry.pixelsPerCell;
            bool mirrored = entry.mirrored;
            bool border = entry.packed;
            entry.state = State.Working;
            entry.job = Task.Run(() => Work(image, layout, folder, capMb, pixelsPerCell, mirrored, border));
            working.Add(entry);
        }

        private static Result Work(MapImage source, AtlasLayout layout, string folder, int capMb, float pixelsPerCell, bool mirrored, bool border)
        {
            var result = new Result();
            try
            {
                ulong key = CacheKey.OfOutline(source, layout, pixelsPerCell, mirrored);
                string path = folder != null ? Path.Combine(folder, CacheKey.FileName(key)) : null;
                MapImage map = null;
                if (path != null && CacheFile.TryRead(path, key, out map, out result.cacheError))
                {
                    result.fromDisk = true;
                    try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); } catch (Exception e) { result.cacheError = e; }
                }
                else
                {
                    map = OutlineMapGenerator.Generate(source, layout, pixelsPerCell, mirrored);
                    if (path != null)
                    {
                        try
                        {
                            CacheFile.Write(path, key, map);
                            if (System.Threading.Interlocked.Increment(ref writes) % TrimEveryWrites == 1) Trim(folder, capMb);
                        }
                        catch (Exception e) { result.cacheError = e; }
                    }
                }

                byte[] rgba = map.Rgba;
                if (border)
                {
                    int wide = PagePacker.Padded(map.Width), high = PagePacker.Padded(map.Height);
                    var padded = new Color32[wide * high];
                    var never = new Color32(OutlineMapGenerator.Never, OutlineMapGenerator.Never, OutlineMapGenerator.Never, 0);
                    for (int i = 0; i < padded.Length; i++) padded[i] = never;
                    for (int y = 0; y < map.Height; y++)
                    {
                        int to = (y + PagePacker.Border) * wide + PagePacker.Border, from = y * map.Width * 4;
                        for (int x = 0; x < map.Width; x++)
                        {
                            int o = from + x * 4;
                            padded[to + x] = new Color32(rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]);
                        }
                    }
                    result.pixels = padded;
                    result.width = wide;
                    result.height = high;
                    result.innerWidth = map.Width;
                    result.innerHeight = map.Height;
                }
                else
                {
                    var pixels = new Color32[map.Width * map.Height];
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        int o = i * 4;
                        pixels[i] = new Color32(rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]);
                    }
                    result.pixels = pixels;
                    result.width = map.Width;
                    result.height = map.Height;
                }
            }
            catch (Exception e)
            {
                result.error = e;
            }
            return result;
        }

        private static void Finish(Entry entry)
        {
            Result result = entry.job.IsFaulted ? new Result { error = entry.job.Exception } : entry.job.Result;
            entry.job = null;
            if (result.cacheError != null)
                Log.WarningOnce("[Weathering] The disk cache of weathering maps could not be read or written. Maps are made again instead: " + result.cacheError,
                    unchecked((int)0x57580201));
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

            var map = new Texture2D(result.width, result.height, TextureFormat.RGBA32, true, true);
            map.name = "WeatheringMap_" + entry.source.name;
            map.SetPixels32(result.pixels);
            map.Apply(true, true);
            if (entry.packed)
            {
                staged.Enqueue(new Staged { entry = entry, map = map, width = result.width, height = result.height,
                    innerWidth = result.innerWidth, innerHeight = result.innerHeight, fromDisk = result.fromDisk });
                return;
            }
            Own(entry, map, result.fromDisk);
        }

        private static void Own(Entry entry, Texture2D map, bool fromDisk)
        {
            Material material = OverlayMaterials.CreateOutline(map, entry.source.name, entry.packed ? OverlayMaterials.PageQueue : 0);
            if (material == null)
            {
                UnityEngine.Object.Destroy(map);
                entry.state = State.Failed;
                return;
            }
            entry.map = map;
            entry.material = material;
            entry.over = OverlayMaterials.CreateOutline(map, entry.source.name, OverlayMaterials.RealtimeQueue);
            entry.fromDisk = fromDisk;
            entry.state = State.Ready;
            if (fromDisk) FromDisk++; else Generated++;
            ReadyVersion++;
        }

        private static bool Settle(Staged piece)
        {
            Entry entry = piece.entry;
            if (entry.source == null)
            {
                Retire(piece.map);
                return true;
            }
            bool resident = (object)piece.map.GpuTexture != null;
            if (!resident)
            {
                piece.map.EnsureGpuResident();
                resident = (object)piece.map.GpuTexture != null;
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
            if (pagesRefused || pages.Count > 0 || OverlayMaterials.OutlineShader == null) return;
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
            if (pagesRefused || packedMaps.Count == 0) return false;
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
            if (pagesRefused || width > PagePacker.LargestPiece || height > PagePacker.LargestPiece) return false;
            try
            {
                packer.Place(width, height, out page, out x, out y);
                while (pages.Count <= page)
                    if (!MakePage()) return false;
                Texture2D target = pages[page].texture;
                for (int mip = 0; mip < PagePacker.MipLevels; mip++)
                    Graphics.CopyTexture(map, 0, mip, 0, 0, width >> mip, height >> mip, target, 0, mip, x >> mip, y >> mip);
                return true;
            }
            catch (Exception e)
            {
                pagesRefused = true;
                Log.Warning("[Weathering] The mod's shared texture for weathering maps could not be made or written. Maps keep textures of their own from here on (more draw calls, nothing else changes): " + e);
                return false;
            }
        }

        internal static void Retire(UnityEngine.Object item)
        {
            if (item != null) retired.Add(new KeyValuePair<int, UnityEngine.Object>(Time.frameCount, item));
        }

        internal static void Clear(bool deleteFiles)
        {
            Drop(outlines);
            Drop(pairs);
            Drop(packedMaps);
            while (staged.Count > 0) Retire(staged.Dequeue().map);
            packer = new PagePacker();
            pagesRefused = false;
            OnPages = 0;
            OffPages = 0;
            NotYetOnGpu = 0;
            queued.Clear();
            working.Clear();
            ReadyVersion++;
            if (deleteFiles) DeleteFiles(Folder);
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

        private static void DeleteFiles(string folder)
        {
            try
            {
                if (folder == null || !Directory.Exists(folder)) return;
                foreach (string file in Directory.GetFiles(folder))
                {
                    if (file.EndsWith(CacheFile.Extension, StringComparison.OrdinalIgnoreCase) || file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                        File.Delete(file);
                }
            }
            catch (Exception e)
            {
                Log.Warning("[Weathering] Could not clear the cache folder: " + e);
            }
        }

        private static void Trim(string folder, int capMb)
        {
            var files = new List<LruPolicy.Entry>();
            foreach (string file in Directory.GetFiles(folder, "*" + CacheFile.Extension))
            {
                var info = new FileInfo(file);
                files.Add(new LruPolicy.Entry { path = file, bytes = info.Length, lastUseTicks = info.LastWriteTimeUtc.Ticks });
            }
            foreach (string file in LruPolicy.ToDelete(files, Math.Max(16, capMb) * 1024L * 1024L)) File.Delete(file);
        }
    }
}
