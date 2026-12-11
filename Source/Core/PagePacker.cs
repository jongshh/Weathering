using System;

namespace Weathering.Core
{
    internal sealed class PagePacker
    {
        internal const int PageSize = 2048;
        internal const int Border = 8;
        internal const int Grid = 16;
        internal const int MipLevels = 4;
        internal const int LargestPiece = 1024;

        private int page;
        private int shelfBottom;
        private int shelfHeight;
        private int cursor;
        private bool any;

        internal int Pages { get { return any ? page + 1 : 0; } }

        internal const int UsualPiece = 528;

        internal bool RoomLeft { get { return any && PageSize - (shelfBottom + shelfHeight) >= UsualPiece; } }

        internal static int Padded(int side)
        {
            int padded = side + 2 * Border;
            return (padded + Grid - 1) / Grid * Grid;
        }

        internal static byte[] Pad(byte[] rgba, int width, int height, out int wide, out int high)
        {
            wide = Padded(width);
            high = Padded(height);
            var padded = new byte[wide * high * 4];
            for (int i = 0; i < padded.Length; i += 4)
            {
                padded[i] = OutlineMapGenerator.Never;
                padded[i + 1] = OutlineMapGenerator.Never;
                padded[i + 2] = OutlineMapGenerator.Neither;
                padded[i + 3] = OutlineMapGenerator.SandNever;
            }
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(rgba, y * width * 4, padded, ((y + Border) * wide + Border) * 4, width * 4);
            return padded;
        }

        internal static bool Fits(int width, int height)
        {
            return width > 0 && height > 0 && Padded(width) <= LargestPiece && Padded(height) <= LargestPiece;
        }

        internal void Place(int width, int height, out int onPage, out int x, out int y)
        {
            if (width <= 0 || height <= 0 || width > PageSize || height > PageSize || width % Grid != 0 || height % Grid != 0)
                throw new ArgumentException("A piece must be a positive multiple of the grid and no larger than a page.");
            if (cursor + width > PageSize)
            {
                shelfBottom += shelfHeight;
                shelfHeight = 0;
                cursor = 0;
            }
            if (shelfBottom + height > PageSize)
            {
                page++;
                shelfBottom = 0;
                shelfHeight = 0;
                cursor = 0;
            }
            any = true;
            onPage = page;
            x = cursor;
            y = shelfBottom;
            cursor += width;
            if (height > shelfHeight) shelfHeight = height;
        }
    }
}
