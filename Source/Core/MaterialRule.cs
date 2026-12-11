namespace Weathering.Core
{
    internal enum MaterialKind : byte
    {
        Other,
        Wood,
        Stone,
        RustingMetal,
        Metal,
        Fabric,
        Leather,
    }

    internal struct MaterialFactors
    {
        public float moss, grime, rust, dust;

        public static MaterialFactors Plain
        {
            get { return new MaterialFactors { moss = 1f, grime = 1f, rust = 0f, dust = 1f }; }
        }
    }

    internal static class MaterialRule
    {
        internal const int Kinds = 7;
        internal const float Most = 2f;

        internal static readonly float[] DefaultMoss = { 1f, 1.4f, 1f, 0.5f, 0.5f, 1.2f, 0.8f };
        internal static readonly float[] DefaultGrime = { 1f, 1.2f, 1f, 1f, 0.8f, 1.4f, 1.2f };
        internal static readonly float[] DefaultDust = { 1f, 1f, 1f, 1f, 1f, 1f, 1f };
        internal const float DefaultRust = 1f;

        internal static MaterialKind Kind(bool metallic, bool woody, bool stony, bool fabric, bool leathery, float rustiness)
        {
            if (metallic) return rustiness > 0f ? MaterialKind.RustingMetal : MaterialKind.Metal;
            if (woody) return MaterialKind.Wood;
            if (stony) return MaterialKind.Stone;
            if (fabric) return MaterialKind.Fabric;
            if (leathery) return MaterialKind.Leather;
            return rustiness > 0f ? MaterialKind.RustingMetal : MaterialKind.Other;
        }

        internal static float Rustiness(float saidRust, int saidKind, bool steel)
        {
            if (saidRust >= 0f) return saidRust;
            if (saidKind >= 0) return saidKind == (int)MaterialKind.RustingMetal ? 1f : 0f;
            return steel ? 1f : 0f;
        }

        internal static MaterialKind Kind(int saidKind, MaterialKind byCategories, float rustiness)
        {
            if (saidKind < 0 || saidKind >= Kinds) return byCategories;
            var said = (MaterialKind)saidKind;
            if (said == MaterialKind.Metal && rustiness > 0f) return MaterialKind.RustingMetal;
            if (said == MaterialKind.RustingMetal && !(rustiness > 0f)) return MaterialKind.Metal;
            return said;
        }

        internal static MaterialFactors Scaled(MaterialFactors of, float moss, float grime, float dust)
        {
            of.moss *= Factor(moss);
            of.grime *= Factor(grime);
            of.dust *= Factor(dust);
            return of;
        }

        private static float Factor(float value)
        {
            return !(value >= 0f) ? 0f : value > Most ? Most : value;
        }

        internal static MaterialFactors Of(MaterialKind kind, float rustiness, Tuning tuning)
        {
            int k = (int)kind;
            float rusts = rustiness > 0f ? (rustiness > 1f ? 1f : rustiness) : 0f;
            return new MaterialFactors
            {
                moss = Read(tuning.materialMoss, k, DefaultMoss),
                grime = Read(tuning.materialGrime, k, DefaultGrime),
                dust = Read(tuning.materialDust, k, DefaultDust),
                rust = rusts * Limit(tuning.materialRust),
            };
        }

        internal static MaterialFactors Furthest(MaterialFactors a, MaterialFactors b)
        {
            return new MaterialFactors
            {
                moss = a.moss > b.moss ? a.moss : b.moss,
                grime = a.grime > b.grime ? a.grime : b.grime,
                rust = a.rust > b.rust ? a.rust : b.rust,
                dust = a.dust > b.dust ? a.dust : b.dust,
            };
        }

        internal static void Split(float factor, out float speed, out float share)
        {
            factor = Limit(factor);
            speed = factor > 1f ? factor : 1f;
            share = factor < 1f ? factor : 1f;
        }

        private static float Read(float[] values, int kind, float[] defaults)
        {
            float value = values != null && kind < values.Length ? values[kind] : defaults[kind];
            return Limit(value);
        }

        private static float Limit(float value)
        {
            if (!(value > 0f)) return 0f;
            return value > Most ? Most : value;
        }
    }
}
