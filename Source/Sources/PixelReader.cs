using System;
using UnityEngine;
using Weathering.Core;

namespace Weathering.Sources
{
    internal static class PixelReader
    {
        internal static MapImage TryRead(Texture2D texture, out string path)
        {
            Exception why;
            return TryRead(texture, out path, out why);
        }

        internal static MapImage TryRead(Texture2D texture, out string path, out Exception why)
        {
            why = null;
            path = "none";
            if (texture == null) return null;
            int width = texture.width;
            int height = texture.height;
            if (width <= 0 || height <= 0 || width > CacheFile.MaxSide || height > CacheFile.MaxSide) return null;

            try
            {
                Waylith.Rendering.Texture2D core = texture.CoreTexture;
                if (core != null)
                {
                    byte[] topDown = core.TryGetCpuMip0();
                    if (topDown != null && topDown.Length == width * height * 4)
                    {
                        path = "cpuMip0";
                        return new MapImage(width, height, MapImage.FlipRows(topDown, width, height, PixelBuffers.Take(topDown.Length)));
                    }
                }
            }
            catch (Exception e)
            {
                why = e;
            }

            try
            {
                Color32[] pixels = texture.GetPixels32();
                if (pixels != null && pixels.Length == width * height)
                {
                    var rgba = PixelBuffers.Take(pixels.Length * 4);
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        Color32 c = pixels[i];
                        int o = i * 4;
                        rgba[o] = c.r;
                        rgba[o + 1] = c.g;
                        rgba[o + 2] = c.b;
                        rgba[o + 3] = c.a;
                    }
                    path = "getPixels32";
                    return new MapImage(width, height, rgba);
                }
            }
            catch (Exception e)
            {
                why = e;
            }
            return null;
        }
    }
}
