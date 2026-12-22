namespace Weathering.Core
{
    internal static class FloorRule
    {
        internal const int Radius = 5;

        internal const float SeamIvyShare = 0.25f;

        internal static bool Lends(Owner wall, bool owned, bool others)
        {
            return wall == Owner.Player ? owned : others;
        }

        internal const float SeamsMostly = 0.5f, LeastPart = 0.1f;

        internal static Amounts Part(Amounts lent, float part)
        {
            if (part >= 1f) return lent;
            if (!(part > 0f)) return default(Amounts);
            return new Amounts((byte)(lent.moss * part + 0.5f), (byte)(lent.grime * part + 0.5f), (byte)(lent.soot * part + 0.5f),
                (byte)(lent.rust * part + 0.5f), (byte)(lent.dust * part + 0.5f), (byte)(lent.ivy * part + 0.5f));
        }

        internal static byte SeamIvy(byte ivy)
        {
            return (byte)(ivy * SeamIvyShare + 0.5f);
        }

        internal static int SeamIvyStep(byte ivy)
        {
            byte shown = SeamIvy(ivy);
            if (shown < Channel.MinVisible) return 0;
            int step = (shown * 16 + 127) / 255;
            return step < 1 ? 1 : step;
        }

        internal static Amounts Amount(Amounts wall, int distance)
        {
            if (distance < 1 || distance > Radius) return default(Amounts);
            float keep = 1f - (distance - 1) / (float)Radius;
            return new Amounts((byte)(wall.moss * keep + 0.5f), (byte)(wall.grime * keep + 0.5f), 0, 0, (byte)(wall.dust * keep + 0.5f), (byte)(wall.ivy * keep + 0.5f));
        }

        internal static void Nearest(int[] sources, int width, int height, int[] nearest, int[] distance, int[] queue)
        {
            int cells = width * height;
            int head = 0, tail = 0;
            for (int i = 0; i < cells; i++)
            {
                if (sources[i] >= 0)
                {
                    nearest[i] = sources[i];
                    distance[i] = 0;
                    queue[tail++] = i;
                }
                else
                {
                    nearest[i] = -1;
                    distance[i] = -1;
                }
            }
            while (head < tail)
            {
                int cell = queue[head++];
                int far = distance[cell] + 1;
                if (far > Radius) continue;
                int x = cell % width, z = cell / width;
                for (int dz = -1; dz <= 1; dz++)
                {
                    int nz = z + dz;
                    if (nz < 0 || nz >= height) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx;
                        if (nx < 0 || nx >= width) continue;
                        int next = nz * width + nx;
                        if (distance[next] >= 0) continue;
                        distance[next] = far;
                        nearest[next] = nearest[cell];
                        queue[tail++] = next;
                    }
                }
            }
        }

        internal static int CellSeed(int x, int z)
        {
            return unchecked(x * 73856093 ^ z * 19349663);
        }
    }
}
