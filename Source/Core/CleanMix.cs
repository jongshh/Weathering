namespace Weathering.Core
{
    internal enum CleanKind : byte
    {
        None = 0,
        Restore = 1,
        Filth = 2,
    }

    internal struct CleanRun
    {
        internal CleanKind kind;
        internal int count;
    }

    internal static class CleanMix
    {
        internal const int MostInARow = 3;

        internal static CleanKind Pick(int restore, int filth, CleanRun run)
        {
            if (restore < 0) return filth < 0 ? CleanKind.None : CleanKind.Filth;
            if (filth < 0) return CleanKind.Restore;
            if (run.count >= MostInARow && run.kind == CleanKind.Restore) return CleanKind.Filth;
            if (run.count >= MostInARow && run.kind == CleanKind.Filth) return CleanKind.Restore;
            return filth < restore ? CleanKind.Filth : CleanKind.Restore;
        }

        internal static CleanRun After(CleanRun run, CleanKind given, bool both)
        {
            if (!both || given == CleanKind.None) return run;
            if (run.kind == given)
            {
                run.count++;
                return run;
            }
            run.kind = given;
            run.count = 1;
            return run;
        }
    }
}
