using System.Globalization;

namespace Weathering.Core
{
    internal static class CacheKey
    {
        internal static ulong OfOutline(MapImage source, AtlasLayout layout, float pixelsPerCell, bool mirrored = false, int marks = 0)
        {
            string header = "wxo|fmt=" + CacheFile.FormatVersion.ToString(CultureInfo.InvariantCulture)
                + "|gen=" + OutlineMapGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|w=" + source.Width.ToString(CultureInfo.InvariantCulture)
                + "|h=" + source.Height.ToString(CultureInfo.InvariantCulture)
                + "|layout=" + layout.Code.ToString(CultureInfo.InvariantCulture)
                + "|ppc=" + ((int)(pixelsPerCell * 4f + 0.5f)).ToString(CultureInfo.InvariantCulture)
                + (mirrored ? "|mirrored" : "")
                + (marks != 0 ? "|marks=" + marks.ToString(CultureInfo.InvariantCulture) + "." + OutlineMapGenerator.MarksVersion.ToString(CultureInfo.InvariantCulture) : "");
            return Hash.Fnv1a(source.Rgba, 0, source.Rgba.Length, Hash.Fnv1a(header));
        }

        internal static ulong OfSeams(MapImage source)
        {
            string header = "wxf|fmt=" + CacheFile.FormatVersion.ToString(CultureInfo.InvariantCulture)
                + "|gen=" + FloorSeamGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|outline=" + OutlineMapGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|w=" + source.Width.ToString(CultureInfo.InvariantCulture)
                + "|h=" + source.Height.ToString(CultureInfo.InvariantCulture);
            return Hash.Fnv1a(source.Rgba, 0, source.Rgba.Length, Hash.Fnv1a(header));
        }

        internal static ulong OfSeamSource(string identity)
        {
            return Hash.Fnv1a("wxs|fmt=" + CacheFile.FormatVersion.ToString(CultureInfo.InvariantCulture)
                + "|gen=" + FloorSeamGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|outline=" + OutlineMapGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|" + identity);
        }

        internal static ulong OfOutlineSource(string identity, AtlasLayout layout, float pixelsPerCell, bool mirrored = false, int marks = 0)
        {
            return Hash.Fnv1a("wxi|fmt=" + CacheFile.FormatVersion.ToString(CultureInfo.InvariantCulture)
                + "|gen=" + OutlineMapGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|layout=" + layout.Code.ToString(CultureInfo.InvariantCulture)
                + "|ppc=" + ((int)(pixelsPerCell * 4f + 0.5f)).ToString(CultureInfo.InvariantCulture)
                + (mirrored ? "|mirrored" : "")
                + (marks != 0 ? "|marks=" + marks.ToString(CultureInfo.InvariantCulture) + "." + OutlineMapGenerator.MarksVersion.ToString(CultureInfo.InvariantCulture) : "")
                + "|" + identity);
        }

        internal static ulong OfFloorPlain()
        {
            return Hash.Fnv1a("wxp|fmt=" + CacheFile.FormatVersion.ToString(CultureInfo.InvariantCulture)
                + "|gen=" + FloorSeamGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|plain=" + FloorSeamGenerator.PlainVersion.ToString(CultureInfo.InvariantCulture)
                + "|outline=" + OutlineMapGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|side=" + FloorSeamGenerator.PlainSide.ToString(CultureInfo.InvariantCulture));
        }

        internal static ulong OfWallBands()
        {
            return Hash.Fnv1a("wxb|fmt=" + CacheFile.FormatVersion.ToString(CultureInfo.InvariantCulture)
                + "|gen=" + WallBandGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|w=" + WallBandGenerator.Width.ToString(CultureInfo.InvariantCulture)
                + "|h=" + WallBandGenerator.Height.ToString(CultureInfo.InvariantCulture));
        }

        internal static ulong OfIvyLeaves(int grid)
        {
            return Hash.Fnv1a("wxi|fmt=" + CacheFile.FormatVersion.ToString(CultureInfo.InvariantCulture)
                + "|gen=" + IvyLeafGenerator.Version.ToString(CultureInfo.InvariantCulture)
                + "|grid=" + grid.ToString(CultureInfo.InvariantCulture)
                + "|side=" + IvyLeafGenerator.Side(grid).ToString(CultureInfo.InvariantCulture));
        }

        internal static string FileName(ulong key)
        {
            return key.ToString("x16", CultureInfo.InvariantCulture) + CacheFile.Extension;
        }
    }
}
