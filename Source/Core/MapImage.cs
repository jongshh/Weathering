using System;

namespace Weathering.Core
{
    internal sealed class MapImage
    {
        public readonly int Width;
        public readonly int Height;
        public readonly byte[] Rgba;

        public MapImage(int width, int height)
            : this(width, height, new byte[checked(width * height * 4)])
        {
        }

        public MapImage(int width, int height, byte[] rgba)
        {
            if (width <= 0 || height <= 0) throw new ArgumentException("Image size must be positive.");
            if (rgba == null || rgba.Length != width * height * 4) throw new ArgumentException("Pixel data does not match the size.");
            Width = width;
            Height = height;
            Rgba = rgba;
        }

        public int Offset(int x, int y)
        {
            return (y * Width + x) * 4;
        }

        public static byte[] FlipRows(byte[] rgba, int width, int height)
        {
            return FlipRows(rgba, width, height, new byte[rgba.Length]);
        }

        public static byte[] FlipRows(byte[] rgba, int width, int height, byte[] result)
        {
            int stride = width * 4;
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(rgba, y * stride, result, (height - 1 - y) * stride, stride);
            return result;
        }
    }

    internal struct AtlasLayout
    {
        public int cols;
        public int rows;
        public float cell;
        public float padding;
        public float content;

        public bool IsAtlas { get { return cols > 1 || rows > 1; } }

        public static AtlasLayout Single
        {
            get { return new AtlasLayout { cols = 1, rows = 1, cell = 1f, padding = 0f, content = 1f }; }
        }

        public static AtlasLayout Link4x4
        {
            get { return new AtlasLayout { cols = 4, rows = 4, cell = 0.25f, padding = 0.03125f, content = 0.1875f }; }
        }

        public int Code { get { return cols * 16 + rows; } }
    }
}
