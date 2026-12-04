using System.Globalization;

namespace Weathering.Core
{
    internal static class CacheKey
    {
        internal static ulong OfOutline(MapImage source, AtlasLayout layout, float pixelsPerCell, bool mirrored = false)
        {
            string header = "wxo|fmt=" + CacheFile.FormatVersion.ToString(CultureInfo.InvariantCulture)
                + "|gen=" + OutlineMapGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|w=" + source.Width.ToString(CultureInfo.InvariantCulture)
                + "|h=" + source.Height.ToString(CultureInfo.InvariantCulture)
                + "|layout=" + layout.Code.ToString(CultureInfo.InvariantCulture)
                + "|ppc=" + ((int)(pixelsPerCell * 4f + 0.5f)).ToString(CultureInfo.InvariantCulture)
                + (mirrored ? "|mirrored" : "");
            return Hash.Fnv1a(source.Rgba, 0, source.Rgba.Length, Hash.Fnv1a(header));
        }

        internal static string FileName(ulong key)
        {
            return key.ToString("x16", CultureInfo.InvariantCulture) + CacheFile.Extension;
        }
    }
}
