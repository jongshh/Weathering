namespace Weathering.Core
{
    internal static class Channel
    {
        internal const int Moss = 0;
        internal const int Grime = 1;
        internal const int Soot = 2;
        internal const int Rust = 3;
        internal const int Dust = 4;
        internal const int Ivy = 5;
        internal const int Count = 6;

        internal const byte MinVisible = 4;
    }

    internal struct Amounts
    {
        public byte moss;
        public byte grime;
        public byte soot;
        public byte rust;
        public byte dust;
        public byte ivy;

        public Amounts(byte moss, byte grime, byte soot, byte rust = 0, byte dust = 0, byte ivy = 0)
        {
            this.moss = moss;
            this.grime = grime;
            this.soot = soot;
            this.rust = rust;
            this.dust = dust;
            this.ivy = ivy;
        }

        public bool Visible
        {
            get
            {
                return moss >= Channel.MinVisible || grime >= Channel.MinVisible || soot >= Channel.MinVisible
                    || rust >= Channel.MinVisible || dust >= Channel.MinVisible || ivy >= Channel.MinVisible;
            }
        }

        public byte Most
        {
            get
            {
                byte most = moss;
                if (grime > most) most = grime;
                if (soot > most) most = soot;
                if (rust > most) most = rust;
                if (dust > most) most = dust;
                if (ivy > most) most = ivy;
                return most;
            }
        }

        public static Amounts Larger(Amounts a, Amounts b)
        {
            if (b.moss > a.moss) a.moss = b.moss;
            if (b.grime > a.grime) a.grime = b.grime;
            if (b.soot > a.soot) a.soot = b.soot;
            if (b.rust > a.rust) a.rust = b.rust;
            if (b.dust > a.dust) a.dust = b.dust;
            if (b.ivy > a.ivy) a.ivy = b.ivy;
            return a;
        }

        public static Amounts Smaller(Amounts a, Amounts b)
        {
            if (b.moss < a.moss) a.moss = b.moss;
            if (b.grime < a.grime) a.grime = b.grime;
            if (b.soot < a.soot) a.soot = b.soot;
            if (b.rust < a.rust) a.rust = b.rust;
            if (b.dust < a.dust) a.dust = b.dust;
            if (b.ivy < a.ivy) a.ivy = b.ivy;
            return a;
        }

        public static byte FromUnit(float value)
        {
            if (!(value > 0f)) return 0;
            if (value >= 1f) return 255;
            return (byte)(value * 255f + 0.5f);
        }
    }
}
