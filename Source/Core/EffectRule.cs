using System;

namespace Weathering.Core
{
    internal static class EffectTuning
    {
        internal static bool bench, door, beauty, clean;
        internal static float benchStrength = 1f, doorStrength = 1f, beautyStrength = 1f, cleanStrength = 1f;
        internal static bool ivyBeauty;
        internal static float start;

        internal static bool Rooms { get { return beauty || clean; } }
    }

    internal static class EffectRule
    {
        internal const float BenchLoss = 0.25f;
        internal const float DoorLoss = 0.40f;
        internal const float BeautyShare = 0.5f;
        internal const float BeautyFlat = 3f;
        internal const float IvyBeautyFlat = 2f;
        internal const float CleanFlat = 2f;
        internal const float WallShare = 0.5f;
        internal const float LeastSpeed = 0.2f;

        private static float Clamp01(float value)
        {
            if (!(value > 0f)) return 0f;
            return value > 1f ? 1f : value;
        }

        private static float Strength(float value)
        {
            if (!(value > 0f)) return 0f;
            return value > 2f ? 2f : value;
        }

        internal const float MostStart = 0.9f;

        internal static float Started(float amount, float start)
        {
            float a = Clamp01(amount), s = Clamp01(start);
            if (s > MostStart) s = MostStart;
            return a > s ? (a - s) / (1f - s) : 0f;
        }

        internal static float ForWall(float strength, bool wall)
        {
            float s = Strength(strength);
            return wall ? s * WallShare : s;
        }

        internal static float Speed(float rust, float loss, float strength)
        {
            float factor = 1f - loss * Clamp01(rust) * Strength(strength);
            return factor < LeastSpeed ? LeastSpeed : factor > 1f ? 1f : factor;
        }

        internal static float Worn(float moss, float grime, float rust)
        {
            return Clamp01(Math.Max(moss, Math.Max(grime, rust)));
        }

        internal static float Beauty(float value, float worn, float strength)
        {
            float w = Clamp01(worn), s = Strength(strength);
            if (!(w > 0f) || !(s > 0f)) return value;
            if (value > 0f) value *= 1f - Clamp01(BeautyShare * w * s);
            return value - BeautyFlat * w * s;
        }

        internal static float IvyBeauty(float value, float ivy, float strength)
        {
            float grown = Clamp01(ivy / AmountModel.IvyPart), s = Strength(strength);
            if (!(grown > 0f) || !(s > 0f)) return value;
            return value + IvyBeautyFlat * grown * s;
        }

        internal static float Dirt(float moss, float grime)
        {
            return Clamp01(Clamp01(grime) + 0.5f * Clamp01(moss));
        }

        internal static float Cleanliness(float value, float dirt, float strength)
        {
            return value - CleanFlat * Clamp01(dirt) * Strength(strength);
        }
    }

    internal static class RoomWords
    {
        internal const float Least = 0.10f, Middle = 0.35f, Heavy = 0.65f;

        private static readonly string[] Names = { "moss-covered", "grimy", "rust-streaked", "sand-dusted" };

        internal static string Describe(float moss, float grime, float rust, float dust)
        {
            float[] amounts = { moss, grime, rust, dust };
            int first = -1, second = -1;
            for (int i = 0; i < amounts.Length; i++)
            {
                if (!(amounts[i] >= Least)) continue;
                if (first < 0 || amounts[i] > amounts[first])
                {
                    second = first;
                    first = i;
                }
                else if (second < 0 || amounts[i] > amounts[second])
                {
                    second = i;
                }
            }
            if (first < 0) return "";
            int degree = Degree(amounts[first]);
            string text = Adverbs[degree] + Names[first];
            if (second >= 0)
            {
                int other = Degree(amounts[second]);
                text += " and " + (other == degree ? "" : other == 1 ? "moderately " : Adverbs[other]) + Names[second];
            }
            return text + " walls and furniture";
        }

        private static readonly string[] Adverbs = { "slightly ", "", "heavily " };

        private static int Degree(float amount)
        {
            if (amount >= Heavy) return 2;
            return amount >= Middle ? 1 : 0;
        }
    }
}
