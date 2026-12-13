namespace Weathering.Core
{
    internal struct BandPiece
    {
        public int side;
        public int source;
    }

    internal static class WallBandPlan
    {
        internal const int Pieces = 8;

        internal static int Build(int exposed, int openCorners, BandPiece[] pieces)
        {
            int count = 0;
            for (int o = 0; o < Pieces; o++)
            {
                int first = o >> 1;
                int second = (o & 1) == 0 ? (first + 1) & 3 : (first + 3) & 3;
                int third = (second + 2) & 3;
                int last = (first + 2) & 3;
                var piece = new BandPiece { side = -1, source = -1 };
                if (Open(exposed, first)) Take(ref piece, first, first);
                else if (Open(exposed, second)) Take(ref piece, second, second);
                else if (Open(openCorners, Corner(first, second))) Take(ref piece, second, 4 + Corner(first, second));
                else if (Open(exposed, third)) Take(ref piece, third, third);
                else if (Open(openCorners, Corner(first, third))) Take(ref piece, third, 4 + Corner(first, third));
                else if (Open(exposed, last)) Take(ref piece, last, last);
                else if (Open(openCorners, Corner(last, second))) Take(ref piece, last, 4 + Corner(last, second));
                else if (Open(openCorners, Corner(last, third))) Take(ref piece, last, 4 + Corner(last, third));
                pieces[o] = piece;
                if (piece.side >= 0) count++;
            }
            return count;
        }

        private static bool Open(int bits, int index)
        {
            return (bits & (1 << index)) != 0;
        }

        private static void Take(ref BandPiece piece, int side, int source)
        {
            piece.side = side;
            piece.source = source;
        }

        internal static int Corner(int a, int b)
        {
            return ((a + 1) & 3) == b ? a : b;
        }

        internal static void SideMiddle(int side, out float x, out float z)
        {
            switch (side & 3)
            {
                case 0: x = 0.5f; z = 1f; break;
                case 1: x = 1f; z = 0.5f; break;
                case 2: x = 0.5f; z = 0f; break;
                default: x = 0f; z = 0.5f; break;
            }
        }

        internal static void CornerPoint(int corner, out float x, out float z)
        {
            switch (corner & 3)
            {
                case 0: x = 1f; z = 1f; break;
                case 1: x = 1f; z = 0f; break;
                case 2: x = 0f; z = 0f; break;
                default: x = 0f; z = 1f; break;
            }
        }

        internal static int CornerOf(int o)
        {
            int first = o >> 1;
            return (o & 1) == 0 ? first : (first + 3) & 3;
        }

        internal static void Coords(int side, float x, float z, out float along, out float depth)
        {
            switch (side & 3)
            {
                case 0: along = x; depth = 1f - z; break;
                case 1: along = z; depth = 1f - x; break;
                case 2: along = x; depth = z; break;
                default: along = z; depth = x; break;
            }
        }

        internal static bool AlongX(int side)
        {
            return (side & 1) == 0;
        }
    }
}
