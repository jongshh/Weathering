using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Weathering.Core
{
    internal static class CacheFile
    {
        internal const ushort FormatVersion = 1;
        internal const string Extension = ".wxm";
        internal const int MaxSide = 8192;
        private const uint Magic = 0x314D5857;

        internal static void Write(string path, ulong key, MapImage image)
        {
            byte[] packed;
            using (var buffer = new MemoryStream())
            {
                using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest, true))
                    gzip.Write(image.Rgba, 0, image.Rgba.Length);
                packed = buffer.ToArray();
            }

            string temp = path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(file))
            {
                writer.Write(Magic);
                writer.Write(FormatVersion);
                writer.Write((ushort)0);
                writer.Write(image.Width);
                writer.Write(image.Height);
                writer.Write(key);
                writer.Write(Crc32(image.Rgba));
                writer.Write(packed.Length);
                writer.Write(packed);
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        internal static bool TryRead(string path, ulong key, out MapImage image)
        {
            Exception error;
            return TryRead(path, key, out image, out error);
        }

        internal static bool TryRead(string path, ulong key, out MapImage image, out Exception error)
        {
            image = null;
            error = null;
            try
            {
                if (!File.Exists(path)) return false;
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new BinaryReader(file))
                {
                    if (file.Length < 32) return false;
                    if (reader.ReadUInt32() != Magic) return false;
                    if (reader.ReadUInt16() != FormatVersion) return false;
                    reader.ReadUInt16();
                    int width = reader.ReadInt32();
                    int height = reader.ReadInt32();
                    if (width <= 0 || height <= 0 || width > MaxSide || height > MaxSide) return false;
                    if (reader.ReadUInt64() != key) return false;
                    uint crc = reader.ReadUInt32();
                    int length = reader.ReadInt32();
                    if (length <= 0 || length != file.Length - file.Position) return false;
                    byte[] packed = reader.ReadBytes(length);
                    if (packed.Length != length) return false;

                    var pixels = new byte[width * height * 4];
                    using (var gzip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
                    {
                        int read = 0;
                        while (read < pixels.Length)
                        {
                            int got = gzip.Read(pixels, read, pixels.Length - read);
                            if (got <= 0) break;
                            read += got;
                        }
                        if (read != pixels.Length || gzip.ReadByte() != -1) return false;
                    }
                    if (Crc32(pixels) != crc) return false;
                    image = new MapImage(width, height, pixels);
                    return true;
                }
            }
            catch (Exception e)
            {
                image = null;
                error = e;
                return false;
            }
        }

        private static uint[] crcTable;

        internal static uint Crc32(byte[] data)
        {
            uint[] table = crcTable;
            if (table == null)
            {
                table = new uint[256];
                for (uint i = 0; i < 256; i++)
                {
                    uint c = i;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320U ^ (c >> 1) : c >> 1;
                    table[i] = c;
                }
                crcTable = table;
            }
            uint crc = 0xFFFFFFFFU;
            for (int i = 0; i < data.Length; i++) crc = table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFU;
        }
    }

    internal static class LruPolicy
    {
        internal struct Entry
        {
            public string path;
            public long bytes;
            public long lastUseTicks;
        }

        internal static List<string> ToDelete(List<Entry> files, long capBytes)
        {
            var result = new List<string>();
            long total = 0;
            for (int i = 0; i < files.Count; i++) total += files[i].bytes;
            if (total <= capBytes) return result;

            var sorted = new List<Entry>(files);
            sorted.Sort((a, b) => a.lastUseTicks != b.lastUseTicks ? a.lastUseTicks.CompareTo(b.lastUseTicks) : string.CompareOrdinal(a.path, b.path));
            for (int i = 0; i < sorted.Count - 1 && total > capBytes; i++)
            {
                result.Add(sorted[i].path);
                total -= sorted[i].bytes;
            }
            return result;
        }
    }
}
