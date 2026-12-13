using System;
using System.Collections.Generic;

namespace Weathering.Core
{
    internal sealed class Scratch
    {
        [ThreadStatic] private static Scratch current;

        private struct Taken
        {
            public Array array;
            public byte kind;
        }

        private const byte KindFloat = 0, KindInt = 1, KindByte = 2, KindBool = 3;

        private readonly List<Taken> taken = new List<Taken>();
        private readonly List<float[]> floats = new List<float[]>();
        private readonly List<int[]> ints = new List<int[]>();
        private readonly List<byte[]> bytes = new List<byte[]>();
        private readonly List<bool[]> bools = new List<bool[]>();
        private long held;

        internal long Held { get { return held; } }

        internal static void Use(Scratch scratch)
        {
            current = scratch;
            if (scratch != null) scratch.Back(0);
        }

        internal static float[] Floats(int length)
        {
            Scratch scratch = current;
            if (scratch == null) return new float[length];
            float[] array = Find(scratch.floats, length);
            if (array == null)
            {
                array = new float[length];
                scratch.held += 4L * length;
            }
            scratch.taken.Add(new Taken { array = array, kind = KindFloat });
            return array;
        }

        internal static int[] Ints(int length)
        {
            Scratch scratch = current;
            if (scratch == null) return new int[length];
            int[] array = Find(scratch.ints, length);
            if (array == null)
            {
                array = new int[length];
                scratch.held += 4L * length;
            }
            scratch.taken.Add(new Taken { array = array, kind = KindInt });
            return array;
        }

        internal static byte[] Bytes(int length)
        {
            Scratch scratch = current;
            if (scratch == null) return new byte[length];
            byte[] array = Find(scratch.bytes, length);
            if (array == null)
            {
                array = new byte[length];
                scratch.held += length;
            }
            scratch.taken.Add(new Taken { array = array, kind = KindByte });
            return array;
        }

        internal static bool[] Bools(int length)
        {
            Scratch scratch = current;
            if (scratch == null) return new bool[length];
            bool[] array = Find(scratch.bools, length);
            if (array == null)
            {
                array = new bool[length];
                scratch.held += length;
            }
            scratch.taken.Add(new Taken { array = array, kind = KindBool });
            return array;
        }

        internal static int Mark()
        {
            Scratch scratch = current;
            return scratch != null ? scratch.taken.Count : 0;
        }

        internal static void Release(int mark)
        {
            Scratch scratch = current;
            if (scratch != null) scratch.Back(mark);
        }

        internal static void Give(Array array)
        {
            Scratch scratch = current;
            if (scratch == null || array == null) return;
            for (int i = scratch.taken.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(scratch.taken[i].array, array)) continue;
                scratch.Free(scratch.taken[i]);
                scratch.taken[i] = new Taken();
                return;
            }
        }

        private void Back(int mark)
        {
            for (int i = taken.Count - 1; i >= mark; i--)
                if (taken[i].array != null) Free(taken[i]);
            if (mark < taken.Count) taken.RemoveRange(mark, taken.Count - mark);
        }

        private void Free(Taken piece)
        {
            switch (piece.kind)
            {
                case KindFloat: floats.Add((float[])piece.array); break;
                case KindInt: ints.Add((int[])piece.array); break;
                case KindByte: bytes.Add((byte[])piece.array); break;
                default: bools.Add((bool[])piece.array); break;
            }
        }

        private static T[] Find<T>(List<T[]> free, int length)
        {
            for (int i = free.Count - 1; i >= 0; i--)
            {
                T[] array = free[i];
                if (array.Length != length) continue;
                free[i] = free[free.Count - 1];
                free.RemoveAt(free.Count - 1);
                Array.Clear(array, 0, length);
                return array;
            }
            return null;
        }
    }

    internal static class PixelBuffers
    {
        internal const long MostHeld = 16L * 1024L * 1024L;
        internal const int LeastLength = 64 * 1024;

        private static readonly object gate = new object();
        private static readonly List<byte[]> free = new List<byte[]>();
        private static long held;

        internal static long Held { get { return System.Threading.Interlocked.Read(ref held); } }

        internal static byte[] Take(int length)
        {
            if (length >= LeastLength)
            {
                lock (gate)
                {
                    for (int i = free.Count - 1; i >= 0; i--)
                    {
                        byte[] array = free[i];
                        if (array.Length != length) continue;
                        free[i] = free[free.Count - 1];
                        free.RemoveAt(free.Count - 1);
                        held -= length;
                        return array;
                    }
                }
            }
            return new byte[length];
        }

        internal static void Give(byte[] array)
        {
            if (array == null || array.Length < LeastLength) return;
            lock (gate)
            {
                if (held + array.Length > MostHeld) return;
                for (int i = 0; i < free.Count; i++)
                    if (ReferenceEquals(free[i], array)) return;
                free.Add(array);
                held += array.Length;
            }
        }

        internal static void Drop()
        {
            lock (gate)
            {
                free.Clear();
                held = 0;
            }
        }
    }
}
