namespace Weathering.Core
{
    internal static class Hash
    {
        internal const ulong FnvOffset = 14695981039346656037UL;
        internal const ulong FnvPrime = 1099511628211UL;

        internal static ulong Fnv1a(byte[] data)
        {
            return Fnv1a(data, 0, data.Length, FnvOffset);
        }

        internal static ulong Fnv1a(byte[] data, int offset, int count, ulong seed)
        {
            ulong hash = seed;
            int end = offset + count;
            for (int i = offset; i < end; i++)
            {
                hash ^= data[i];
                hash *= FnvPrime;
            }
            return hash;
        }

        internal static ulong Fnv1a(string text)
        {
            ulong hash = FnvOffset;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                hash ^= (byte)(c & 0xFF);
                hash *= FnvPrime;
                hash ^= (byte)(c >> 8);
                hash *= FnvPrime;
            }
            return hash;
        }

        internal static uint Mix(uint value)
        {
            value ^= value >> 16;
            value *= 0x7FEB352DU;
            value ^= value >> 15;
            value *= 0x846CA68BU;
            value ^= value >> 16;
            return value;
        }

        internal static uint Mix(int a, int b)
        {
            return Mix((uint)a * 0x9E3779B9U ^ Mix((uint)b + 0x85EBCA6BU));
        }

        internal static float Unit(uint hash)
        {
            return (hash >> 8) * (1f / 16777216f);
        }

        internal static float Unit(int a, int b)
        {
            return Unit(Mix(a, b));
        }
    }
}
