using System;

namespace Weathering.Core
{
    internal struct AmountInput
    {
        public float ageDays;
        public bool ancient;
        public bool overgrown;
        public float start;
        public bool shipped;
        public float landedDays;
        public Owner owner;
        public Place place;
        public bool holed;
        public float wetness;
        public float warmth;
        public float dryness;
        public float heat;
        public bool sandless;
        public float dryGround;
        public float winter;
        public bool burning;
        public bool airless;
        public bool underground;
        public float rustFactor;
        public bool material;
        public float mossFactor;
        public float grimeFactor;
        public float dustFactor;
        public int seed;
    }

    internal static class AmountModel
    {
        internal const float Variation = 0.25f;
        internal const float PorchMoss = 0.6f;
        internal const float ShutInMoss = 0.5f;
        internal const float RemnantMoss = 0.3f;
        internal const float IndoorStain = 0.25f;
        internal const float FactionSkyStainCap = 0.25f;
        internal const float FactionIndoorStainCap = 0.05f;
        internal const float FactionSkyGrowthCap = 0.15f;
        internal const float FactionIndoorGrowthCap = 0f;

        internal static float StainCeiling(Owner owner, Place place)
        {
            if (owner != Owner.Faction) return 1f;
            return Places.Outdoors(place) ? FactionSkyStainCap : FactionIndoorStainCap;
        }

        internal static float GrowthCeiling(Owner owner, Place place)
        {
            if (owner != Owner.Faction) return 1f;
            if (place == Place.Porch) return FactionSkyGrowthCap * PorchMoss;
            return place == Place.Sky ? FactionSkyGrowthCap : FactionIndoorGrowthCap;
        }

        internal static float MossRate(Place place)
        {
            if (place == Place.Porch) return PorchMoss;
            return place == Place.Indoor ? 0f : 1f;
        }

        internal static float MossShare(Place place)
        {
            return place == Place.IndoorSoil ? ShutInMoss : 1f;
        }

        internal static float StainRate(Place place)
        {
            return Places.Outdoors(place) ? 1f : IndoorStain;
        }

        internal static float DustRate(Place place)
        {
            return Places.Outdoors(place) ? 1f : 0f;
        }

        internal static float SettlementDays(float unit, Tuning tuning)
        {
            float low = tuning.settlementDaysMin, high = tuning.settlementDaysMax;
            if (!(low > 0f)) low = 0f;
            if (!(high > 0f)) high = 0f;
            if (high < low)
            {
                float swap = low;
                low = high;
                high = swap;
            }
            return low + (high - low) * Clamp01(unit);
        }

        internal const float IvyPart = 0.5f;

        internal const float RoofedIvy = 0.6f;

        internal static float IvyLight(Place place, bool holed)
        {
            if (place == Place.Sky) return 1f;
            return place == Place.Porch || holed ? RoofedIvy : 0f;
        }

        internal const float RemnantIvy = 0.3f;

        internal static float IvyCeiling(Owner owner, Place place)
        {
            if (owner != Owner.Faction) return 1f;
            return Places.Outdoors(place) ? FactionSkyGrowthCap : FactionIndoorGrowthCap;
        }

        internal const float UndergroundMoss = 0.5f;

        internal static float PlaceSpeed(Place place, Tuning tuning)
        {
            float speed = Places.Outdoors(place) ? tuning.outdoorSpeed : tuning.indoorSpeed;
            return speed > 0f ? speed : 0f;
        }

        internal static Amounts Compute(AmountInput input, Tuning tuning)
        {
            if (!tuning.enabled) return default(Amounts);
            if (!PlaceRule.Allowed(input.place, input.airless, input.underground, tuning) || !PlaceRule.Owned(input.owner, tuning)) return default(Amounts);

            float cap = Clamp01(tuning.cap);
            if (cap <= 0f) return default(Amounts);
            Bases bases = BasesOf(input, tuning, cap);
            return Finish(input, tuning, bases);
        }

        internal struct Bases
        {
            public float moss, grime, rust, dust, ivy;
        }

        private static Bases BasesOf(AmountInput input, Tuning tuning, float cap)
        {
            float vary = 1f - Variation + 2f * Variation * Hash.Unit(input.seed, 900);
            float stainCeiling = StainCeiling(input.owner, input.place), growthCeiling = GrowthCeiling(input.owner, input.place);
            float scale = cap * vary;

            AmountInput growing = input;
            if (input.shipped)
            {
                float since = input.landedDays > 0f ? input.landedDays : 0f;
                growing.ageDays = input.ancient || since < input.ageDays ? since : input.ageDays;
                growing.ancient = false;
                growing.start = 0f;
            }
            float mossSpeed, mossShare, grimeSpeed, grimeShare, rustSpeed, rustShare, dustSpeed, dustShare;
            MaterialRule.Split(input.material ? input.mossFactor : 1f, out mossSpeed, out mossShare);
            MaterialRule.Split(input.material ? input.grimeFactor : 1f, out grimeSpeed, out grimeShare);
            MaterialRule.Split(input.rustFactor, out rustSpeed, out rustShare);
            MaterialRule.Split(input.material ? input.dustFactor : 1f, out dustSpeed, out dustShare);
            float placeSpeed = PlaceSpeed(input.place, tuning);
            bool remnant = growing.ancient && growing.overgrown;
            float mossRate = MossRate(input.place), mossPart = MossShare(input.place);
            if (mossRate <= 0f && remnant)
            {
                mossRate = 1f;
                mossPart = RemnantMoss;
            }
            float mossBasis = mossPart * Basis(growing, tuning, mossRate * mossSpeed * placeSpeed, scale, growthCeiling);
            float stainRate = StainRate(input.place) * placeSpeed;
            float grimeBasis = Basis(input, tuning, stainRate * grimeSpeed, scale, stainCeiling);
            AmountInput rusting = input;
            bool rustless = false;
            if (input.airless && Places.Outdoors(input.place))
            {
                if (!input.shipped)
                {
                    rustless = true;
                }
                else if (!input.ancient)
                {
                    float before = input.ageDays - (input.landedDays > 0f ? input.landedDays : 0f);
                    rusting.ageDays = before > 0f ? before : 0f;
                }
            }
            float rustBasis = rustShare > 0f && !rustless ? Basis(rusting, tuning, stainRate * rustSpeed, scale, stainCeiling) : 0f;
            float dustBasis = Basis(growing, tuning, DustRate(input.place) * dustSpeed * placeSpeed, scale, growthCeiling);
            float light = IvyLight(input.place, input.holed);
            if (light <= 0f && remnant) light = RemnantIvy;
            float ivyBasis = light > 0f ? light * Basis(growing, tuning, mossSpeed * placeSpeed, scale, IvyCeiling(input.owner, input.place)) : 0f;

            return new Bases { moss = mossBasis, grime = grimeBasis, rust = rustBasis, dust = dustBasis, ivy = ivyBasis };
        }

        private static Amounts Finish(AmountInput input, Tuning tuning, Bases bases)
        {
            float wet = Clamp01(input.wetness);
            float intact = input.burning ? 0f : 1f;
            float mossShare, grimeShare, rustShare, dustShare, unused;
            MaterialRule.Split(input.material ? input.mossFactor : 1f, out unused, out mossShare);
            MaterialRule.Split(input.material ? input.grimeFactor : 1f, out unused, out grimeShare);
            MaterialRule.Split(input.rustFactor, out unused, out rustShare);
            MaterialRule.Split(input.material ? input.dustFactor : 1f, out unused, out dustShare);
            float mossBasis = bases.moss, grimeBasis = bases.grime, rustBasis = bases.rust, dustBasis = bases.dust;

            float held = Clamp01(wet - (input.dryGround > 0f ? input.dryGround : 0f));
            float dark = input.underground ? UndergroundMoss : 1f;
            float moss = tuning.moss ? mossBasis * dark * held * Clamp01(input.warmth) * mossShare * intact * tuning.mossStrength : 0f;
            float grime = tuning.grime ? grimeBasis * (0.5f + 0.5f * wet) * grimeShare * tuning.grimeStrength : 0f;
            float rust = tuning.rust ? rustBasis * (0.4f + 0.6f * wet) * rustShare * intact * tuning.rustStrength : 0f;
            float dust = tuning.dust && !input.sandless ? dustBasis * Clamp01(input.dryness) * Clamp01(input.heat) * dustShare * intact * tuning.dustStrength : 0f;
            float ivy = tuning.ivy && !input.underground ? bases.ivy * held * Clamp01(input.warmth) * Climate.IvyShare(wet, input.heat) * (1f - Clamp01(input.winter)) * IvyPart * mossShare * intact * tuning.ivyStrength : 0f;
            return new Amounts(Amounts.FromUnit(moss), Amounts.FromUnit(grime), 0, Amounts.FromUnit(rust), Amounts.FromUnit(dust), Amounts.FromUnit(ivy));
        }

        internal static Amounts Compute(AmountInput input, Tuning tuning, PlacePast past, int since, int epochTick)
        {
            if (past.holed) input.holed = true;
            int first = FirstChange(past, since);
            if (first < 0) return Compute(input, tuning);
            if (!tuning.enabled) return default(Amounts);
            if (!PlaceRule.Allowed(input.place, input.airless, input.underground, tuning) || !PlaceRule.Owned(input.owner, tuning)) return default(Amounts);
            float cap = Clamp01(tuning.cap);
            if (cap <= 0f) return default(Amounts);
            int from = Math.Min(past.TickAt(first), epochTick);
            byte was = past.BeforeAt(first);
            Bases bases = CellStates.IsPlace(was) ? BasesOf(Earlier(input, epochTick - from, was), tuning, cap) : default(Bases);
            for (int i = first; i < past.count; i++)
            {
                int begin = Math.Min(past.TickAt(i), epochTick);
                int end = i + 1 < past.count ? Math.Min(past.TickAt(i + 1), epochTick) : epochTick;
                byte state = i + 1 < past.count ? past.BeforeAt(i + 1) : CellStates.Of(input.place, input.holed);
                if (end <= begin || !CellStates.IsPlace(state)) continue;
                bases = GrowOn(bases, input, state, tuning, cap, (end - begin) / (float)Schedule.TicksPerDay);
            }
            return Finish(input, tuning, bases);
        }

        internal static int SinceTick(AmountInput input, int epochTick)
        {
            float days = input.ageDays;
            if (input.shipped)
            {
                float landed = input.landedDays > 0f ? input.landedDays : 0f;
                if (input.ancient || landed < days) days = landed;
            }
            if (!(days > 0f)) return epochTick;
            double since = epochTick - (double)days * Schedule.TicksPerDay;
            return since <= int.MinValue ? int.MinValue : (int)since;
        }

        internal static int FirstChange(PlacePast past, int since)
        {
            long after = (long)since + PastRule.SettleTicks;
            for (int i = 0; i < past.count; i++)
                if (past.TickAt(i) > after) return i;
            return -1;
        }

        private static AmountInput Earlier(AmountInput input, int ticks, byte state)
        {
            float days = ticks > 0 ? ticks / (float)Schedule.TicksPerDay : 0f;
            input.place = CellStates.PlaceOf(state);
            input.holed = CellStates.Holed(state);
            input.ageDays = input.ageDays > days ? input.ageDays - days : 0f;
            input.landedDays = input.landedDays > days ? input.landedDays - days : 0f;
            return input;
        }

        private static Bases GrowOn(Bases bases, AmountInput input, byte state, Tuning tuning, float cap, float days)
        {
            Place place = CellStates.PlaceOf(state);
            float vary = 1f - Variation + 2f * Variation * Hash.Unit(input.seed, 900);
            float scale = cap * vary;
            float growthCeiling = GrowthCeiling(input.owner, place), stainCeiling = StainCeiling(input.owner, place);
            float mossSpeed, grimeSpeed, rustSpeed, dustSpeed, rustShare, unused;
            MaterialRule.Split(input.material ? input.mossFactor : 1f, out mossSpeed, out unused);
            MaterialRule.Split(input.material ? input.grimeFactor : 1f, out grimeSpeed, out unused);
            MaterialRule.Split(input.rustFactor, out rustSpeed, out rustShare);
            MaterialRule.Split(input.material ? input.dustFactor : 1f, out dustSpeed, out unused);
            float placeSpeed = PlaceSpeed(place, tuning);
            float stainRate = StainRate(place) * placeSpeed;
            bool rusts = rustShare > 0f && !(input.airless && Places.Outdoors(place));
            bases.moss = Grow(bases.moss, MossRate(place) * mossSpeed * placeSpeed, days, tuning, scale, growthCeiling, MossShare(place));
            float light = IvyLight(place, CellStates.Holed(state));
            if (light > 0f) bases.ivy = Grow(bases.ivy, mossSpeed * placeSpeed, days, tuning, scale, IvyCeiling(input.owner, place), light);
            bases.grime = Grow(bases.grime, stainRate * grimeSpeed, days, tuning, scale, stainCeiling, 1f);
            if (rusts) bases.rust = Grow(bases.rust, stainRate * rustSpeed, days, tuning, scale, stainCeiling, 1f);
            bases.dust = Grow(bases.dust, DustRate(place) * dustSpeed * placeSpeed, days, tuning, scale, growthCeiling, 1f);
            return bases;
        }

        private static float Grow(float basis, float rate, float days, Tuning tuning, float scale, float ceiling, float share)
        {
            if (!(rate > 0f) || !(days > 0f) || !(share > 0f) || !(scale > 0f)) return basis;
            float had = basis / share;
            if (had >= ceiling) return basis;
            float grown = had / scale;
            if (grown >= 1f) return basis;
            float x = grown > 0f ? 1f - (float)Math.Sqrt(1f - grown) : 0f;
            float next = AgeCurve(tuning.daysToFull > 0f ? x + rate * days / tuning.daysToFull : 1f);
            next = Clamp01(scale * next);
            if (next > ceiling) next = ceiling;
            next *= share;
            return next > basis ? next : basis;
        }

        private static float Basis(AmountInput input, Tuning tuning, float rate, float scale, float ceiling)
        {
            if (!(rate > 0f)) return 0f;
            float grown = input.ancient ? 1f : AgeCurve(tuning.daysToFull > 0f ? rate * input.ageDays / tuning.daysToFull : 1f);
            if (!input.ancient && input.start > 0f) grown = input.start >= 1f ? 1f : input.start + (1f - input.start) * grown;
            float basis = Clamp01(scale * grown);
            return basis > ceiling ? ceiling : basis;
        }

        internal static float AgeCurve(float x)
        {
            if (!(x > 0f)) return 0f;
            if (x >= 1f) return 1f;
            return x * (2f - x);
        }

        private static float Clamp01(float value)
        {
            if (!(value > 0f)) return 0f;
            return value > 1f ? 1f : value;
        }
    }

    internal static class Climate
    {
        internal const int Months = 12;

        internal static void Read(float rainfall, float swampiness, float temperature, bool vacuum,
            out float wetness, out float warmth, out float dryness, out float heat)
        {
            Read(rainfall, swampiness, temperature, null, vacuum, out wetness, out warmth, out dryness, out heat);
        }

        internal static void Read(float rainfall, float swampiness, float temperature, float[] months, bool vacuum,
            out float wetness, out float warmth, out float dryness, out float heat)
        {
            if (vacuum)
            {
                wetness = 0f;
                warmth = 0f;
                dryness = 0f;
                heat = 0f;
                return;
            }
            wetness = Wetness(rainfall, swampiness);
            warmth = Warmth(temperature);
            dryness = Dryness(rainfall);
            heat = Heat(temperature);
            float growing = GrowingShare(months), hot = HotShare(months);
            if (growing > warmth) warmth = growing;
            if (hot > heat) heat = hot;
        }

        internal const float PocketWetness = 0.5f;

        internal static float PocketWet(float above)
        {
            return above >= 0f ? Clamp01(above) : PocketWetness;
        }

        internal static void Pocket(float temperature, float above, out float wetness, out float warmth, out float dryness, out float heat, out float winter)
        {
            var year = new float[Months];
            for (int i = 0; i < Months; i++) year[i] = temperature;
            Read(0f, 0f, temperature, year, false, out wetness, out warmth, out dryness, out heat);
            wetness = PocketWet(above);
            dryness = 0f;
            winter = 1f - WinterShare(year);
        }

        internal static float GrowingShare(float[] months)
        {
            if (months == null || months.Length < Months) return 0f;
            float sum = 0f;
            for (int i = 0; i < Months; i++) sum += Clamp01(months[i] / 8f) * Clamp01((50f - months[i]) / 15f);
            return Clamp01(sum / (Months / 2));
        }

        internal const float HotFrom = 0f, HotFull = 15f;

        internal static float HotShare(float[] months)
        {
            if (months == null || months.Length < Months) return 0f;
            float sum = 0f;
            for (int i = 0; i < Months; i++) sum += Clamp01((months[i] - HotFrom) / (HotFull - HotFrom));
            return Clamp01(sum / (Months / 2));
        }

        internal const float SandHolds = 0.5f;

        internal static float GroundWetness(float rainfall, float swampiness, bool sandy)
        {
            float wetness = Wetness(rainfall, swampiness);
            return sandy ? wetness * SandHolds : wetness;
        }

        internal const float WinterNone = -35f, WinterAll = -5f;

        internal static float WinterShare(float[] months)
        {
            if (months == null || months.Length < Months) return 1f;
            float coldest = months[0];
            for (int i = 1; i < Months; i++)
                if (months[i] < coldest) coldest = months[i];
            return Clamp01((coldest - WinterNone) / (WinterAll - WinterNone));
        }

        internal const int DaysPerMonth = 5, DaysPerYear = Months * DaysPerMonth;

        internal static float SpanAverage(float[] months, float yearAverage, long fromDay, float days)
        {
            if (months == null || months.Length < Months) return yearAverage;
            int count = !(days >= 1f) ? 1 : days >= DaysPerYear ? DaysPerYear : (int)(days + 0.5f);
            int day = (int)(((fromDay % DaysPerYear) + DaysPerYear) % DaysPerYear);
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                sum += months[day / DaysPerMonth];
                if (++day == DaysPerYear) day = 0;
            }
            return sum / count;
        }

        internal const float ChillFrom = 10f, ChillFull = -15f;

        internal static float Chill(float temperature)
        {
            return Clamp01((ChillFrom - temperature) / (ChillFrom - ChillFull));
        }

        internal static float Wetness(float rainfall, float swampiness)
        {
            return Clamp01((rainfall - 300f) / 1500f + 0.25f * Clamp01(swampiness));
        }

        internal static float Dryness(float rainfall)
        {
            return Clamp01((700f - rainfall) / 400f);
        }

        internal static float Heat(float temperature)
        {
            return Clamp01(temperature / 15f);
        }

        internal static float IvyShare(float wetness, float heat)
        {
            return (0.6f + 0.4f * Clamp01(heat)) * (0.75f + 0.25f * Clamp01(wetness));
        }

        internal static float Warmth(float temperature)
        {
            return Clamp01((temperature + 10f) / 18f) * Clamp01((50f - temperature) / 15f);
        }

        private static float Clamp01(float value)
        {
            if (!(value > 0f)) return 0f;
            return value > 1f ? 1f : value;
        }
    }
}
