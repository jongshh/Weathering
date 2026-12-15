using System;
using System.Globalization;
using System.IO;

namespace Weathering.Core
{
    internal static class SeamIndex
    {
        internal const string Extension = ".wxs";
        private const uint Magic = 0x31535857;
        private const int Length = 14;

        internal static string FileName(ulong id)
        {
            return id.ToString("x16", CultureInfo.InvariantCulture) + Extension;
        }

        internal const string PictureExtension = ".wxi";

        internal static string PictureFileName(ulong id)
        {
            return id.ToString("x16", CultureInfo.InvariantCulture) + PictureExtension;
        }

        internal static void Write(string path, ulong key, bool plain)
        {
            var bytes = new byte[Length];
            BitConverter.GetBytes(Magic).CopyTo(bytes, 0);
            BitConverter.GetBytes(key).CopyTo(bytes, 4);
            bytes[12] = (byte)(plain ? 1 : 0);
            bytes[13] = Check(bytes);
            string temp = path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        internal static bool TryRead(string path, out ulong key, out bool plain)
        {
            key = 0;
            plain = false;
            try
            {
                if (!File.Exists(path)) return false;
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length != Length || BitConverter.ToUInt32(bytes, 0) != Magic || bytes[13] != Check(bytes) || bytes[12] > 1) return false;
                key = BitConverter.ToUInt64(bytes, 4);
                plain = bytes[12] == 1;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static byte Check(byte[] bytes)
        {
            int sum = 0x5A;
            for (int i = 0; i < Length - 1; i++) sum = (sum * 31 + bytes[i]) & 0xFF;
            return (byte)sum;
        }
    }
}
