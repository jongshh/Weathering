using System;
using System.IO;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Render
{
    internal static class IvyLeaves
    {
        private static Texture2D[] maps;
        private static bool failed;

        internal static bool FromDisk;
        internal static double PreparedMs;

        internal static bool Ready { get { return maps != null; } }

        internal static Texture2D Map(int grid)
        {
            return maps != null ? maps[grid] : null;
        }

        internal static void Prepare()
        {
            if (maps != null || failed) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var made = new Texture2D[IvyLeafGenerator.Grids];
            try
            {
                string folder = MapCache.Folder;
                bool allFromDisk = true;
                Exception cacheError = null;
                for (int g = 0; g < IvyLeafGenerator.Grids; g++)
                {
                    int side = IvyLeafGenerator.Side(g);
                    ulong key = CacheKey.OfIvyLeaves(g);
                    string path = folder != null ? Path.Combine(folder, CacheKey.FileName(key)) : null;
                    MapImage image = null;
                    Exception error = null;
                    bool fromDisk = path != null && CacheFile.TryRead(path, key, out image, out error) && image.Width == side && image.Height == side;
                    if (error != null && cacheError == null) cacheError = error;
                    if (!fromDisk)
                    {
                        allFromDisk = false;
                        image = IvyLeafGenerator.Generate(g);
                        if (path != null)
                        {
                            try { CacheFile.Write(path, key, image); }
                            catch (Exception e) { if (cacheError == null) cacheError = e; }
                        }
                    }
                    var texture = new Texture2D(side, side, TextureFormat.RGBA32, false, true);
                    texture.name = "Weathering_IvyLeaves" + g;
                    texture.wrapMode = TextureWrapMode.Repeat;
                    texture.filterMode = FilterMode.Bilinear;
                    texture.SetPixels32(ToPixels(image.Rgba));
                    texture.Apply(false, false);
                    made[g] = texture;
                }
                if (cacheError != null)
                    Log.WarningOnce("[Weathering] The disk cache of weathering maps could not be read or written. Maps are made again instead: " + cacheError,
                        unchecked((int)0x57580204));
                FromDisk = allFromDisk;
                maps = made;
                OverlayMaterials.ApplyAll();
            }
            catch (Exception e)
            {
                failed = true;
                for (int g = 0; g < made.Length; g++)
                    if (made[g] != null) UnityEngine.Object.Destroy(made[g]);
                Log.Error("[Weathering] Making the ivy's leaves ready failed. The shader works them out as before: " + e);
            }
            finally
            {
                PreparedMs = clock.Elapsed.TotalMilliseconds;
            }
        }

        internal static void Forget()
        {
            if (maps != null)
                for (int g = 0; g < maps.Length; g++) UnityEngine.Object.Destroy(maps[g]);
            maps = null;
            failed = false;
            OverlayMaterials.ApplyAll();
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
    }
}
