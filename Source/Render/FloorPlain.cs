using System;
using System.IO;
using UnityEngine;
using Verse;
using Weathering.Core;

namespace Weathering.Render
{
    internal static class FloorPlain
    {
        private static Texture2D map;
        private static Material material;
        private static bool failed;

        internal static bool FromDisk;
        internal static double PreparedMs;

        internal static bool Off;

        internal static Material Material { get { return Off ? null : material; } }
        internal static bool Ready { get { return material != null; } }

        internal static void Prepare()
        {
            if (material != null || failed) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (OverlayMaterials.OutlineShader == null)
                {
                    failed = true;
                    return;
                }
                ulong key = CacheKey.OfFloorPlain();
                string folder = MapCache.Folder;
                string path = folder != null ? Path.Combine(folder, CacheKey.FileName(key)) : null;
                MapImage image = null;
                Exception cacheError = null;
                FromDisk = path != null && CacheFile.TryRead(path, key, out image, out cacheError)
                    && image.Width == FloorSeamGenerator.PlainSide && image.Height == FloorSeamGenerator.PlainSide;
                if (!FromDisk)
                {
                    image = FloorSeamGenerator.Plain();
                    if (path != null)
                    {
                        try { CacheFile.Write(path, key, image); }
                        catch (Exception e) { cacheError = e; }
                    }
                }
                if (cacheError != null)
                    Log.WarningOnce("[Weathering] The disk cache of weathering maps could not be read or written. Maps are made again instead: " + cacheError,
                        unchecked((int)0x57580202));

                var texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, true, true);
                texture.name = "WeatheringMap_FloorPlain";
                texture.wrapMode = TextureWrapMode.Repeat;
                texture.SetPixels32(ToPixels(image.Rgba));
                byte[][] levels = MipLevels.Build(image.Rgba, image.Width, image.Height);
                if (texture.mipmapCount == levels.Length + 1)
                {
                    for (int i = 0; i < levels.Length; i++) texture.SetPixels32(ToPixels(levels[i]), i + 1);
                    texture.Apply(false, false);
                }
                else texture.Apply(true, false);
                Material made = OverlayMaterials.CreateOutline(texture, "FloorPlain", OverlayMaterials.FloorQueue);
                if (made == null)
                {
                    UnityEngine.Object.Destroy(texture);
                    failed = true;
                    return;
                }
                map = texture;
                material = made;
            }
            catch (Exception e)
            {
                failed = true;
                Log.Error("[Weathering] Making the map of the floors without seams ready failed. Such floors keep the marks they had: " + e);
            }
            finally
            {
                PreparedMs = clock.Elapsed.TotalMilliseconds;
            }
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
