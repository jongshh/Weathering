namespace Weathering.Core
{
    internal static class Channel
    {
        internal const int Moss = 0;
        internal const int Grime = 1;
        internal const int Soot = 2;
        internal const int Rust = 3;
        internal const int Dust = 4;
        internal const int Count = 5;

        internal const byte MinVisible = 4;
    }

    internal struct Amounts
    {
        public byte moss;
        public byte grime;
        public byte soot;
        public byte rust;
        public byte dust;

        public Amounts(byte moss, byte grime, byte soot, byte rust = 0, byte dust = 0)
        {
            this.moss = moss;
            this.grime = grime;
            this.soot = soot;
            this.rust = rust;
            this.dust = dust;
        }

        public bool Visible
        {
            get
            {
                return moss >= Channel.MinVisible || grime >= Channel.MinVisible || soot >= Channel.MinVisible
                    || rust >= Channel.MinVisible || dust >= Channel.MinVisible;
            }
        }

        public static byte FromUnit(float value)
        {
            if (!(value > 0f)) return 0;
            if (value >= 1f) return 255;
            return (byte)(value * 255f + 0.5f);
        }
    }
}
