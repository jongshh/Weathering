using System;
using RimWorld;
using Verse;
using Weathering.Core;
using Weathering.Sources;

namespace Weathering.Effects
{
    internal abstract class StatPart_Weathering : StatPart
    {
        internal readonly int kind;
        private bool failed;

        internal static bool Measure;
        internal static readonly long[] Calls = new long[EffectsSwitch.Kinds];
        internal static readonly long[] Ticks = new long[EffectsSwitch.Kinds];

        protected StatPart_Weathering(int kind)
        {
            this.kind = kind;
        }

        protected abstract float Apply(float value, Amounts amounts, Building building);

        protected static float Share(byte amount)
        {
            return EffectRule.Started(amount / 255f, EffectTuning.start);
        }

        protected static bool IsWall(Building building)
        {
            return Weatherable.KindOf(building.def) == Weatherable.Kind.Wall;
        }

        private static Building Subject(StatRequest req)
        {
            if (!req.HasThing) return null;
            var building = req.Thing as Building;
            return building != null && building.Spawned ? building : null;
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (failed) return;
            long began = Measure ? Meter.Now() : 0L;
            try
            {
                Building building = Subject(req);
                if (building != null) val = Apply(val, AmountTable.For(building), building);
            }
            catch (Exception e)
            {
                failed = true;
                Log.Error("[Weathering] An effect on the stat " + (parentStat != null ? parentStat.defName : "?") + " failed and is switched off for this session: " + e);
            }
            if (Measure)
            {
                Calls[kind]++;
                Ticks[kind] += Meter.Now() - began;
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (failed) return null;
            try
            {
                Building building = Subject(req);
                if (building == null) return null;
                Amounts amounts = AmountTable.For(building);
                float one = Apply(1f, amounts, building), ten = Apply(10f, amounts, building);
                if (one == 1f && ten == 10f) return null;
                float factor = (ten - one) / 9f, offset = one - factor;
                string text = "WX_EffectLine".Translate() + ":";
                if (Math.Abs(factor - 1f) > 0.0005f) text += " x" + factor.ToStringPercent();
                if (Math.Abs(offset) > 0.0005f) text += " " + offset.ToString("+0.##;-0.##");
                return text;
            }
            catch (Exception e)
            {
                failed = true;
                Log.Error("[Weathering] Explaining an effect on the stat " + (parentStat != null ? parentStat.defName : "?") + " failed. The effect is switched off for this session: " + e);
                return null;
            }
        }
    }

    internal sealed class StatPart_WeatheringBench : StatPart_Weathering
    {
        public StatPart_WeatheringBench() : base(EffectsSwitch.Bench) { }

        protected override float Apply(float value, Amounts amounts, Building building)
        {
            return amounts.rust == 0 ? value : value * EffectRule.Speed(Share(amounts.rust), EffectRule.BenchLoss, EffectTuning.benchStrength);
        }
    }

    internal sealed class StatPart_WeatheringDoor : StatPart_Weathering
    {
        public StatPart_WeatheringDoor() : base(EffectsSwitch.Door) { }

        protected override float Apply(float value, Amounts amounts, Building building)
        {
            return amounts.rust == 0 ? value : value * EffectRule.Speed(Share(amounts.rust), EffectRule.DoorLoss, EffectTuning.doorStrength);
        }
    }

    internal sealed class StatPart_WeatheringBeauty : StatPart_Weathering
    {
        public StatPart_WeatheringBeauty() : base(EffectsSwitch.Beauty) { }

        protected override float Apply(float value, Amounts amounts, Building building)
        {
            if (amounts.moss == 0 && amounts.ivy == 0 && amounts.grime == 0 && amounts.rust == 0) return value;
            float strength = EffectRule.ForWall(EffectTuning.beautyStrength, IsWall(building));
            if (EffectTuning.ivyBeauty)
                return EffectRule.IvyBeauty(EffectRule.Beauty(value, EffectRule.Worn(Share(amounts.moss), Share(amounts.grime), Share(amounts.rust)), strength),
                    amounts.ivy / 255f, strength);
            return EffectRule.Beauty(value, EffectRule.Worn(Share(Math.Max(amounts.moss, amounts.ivy)), Share(amounts.grime), Share(amounts.rust)), strength);
        }
    }

    internal sealed class StatPart_WeatheringClean : StatPart_Weathering
    {
        public StatPart_WeatheringClean() : base(EffectsSwitch.Clean) { }

        protected override float Apply(float value, Amounts amounts, Building building)
        {
            if (amounts.moss == 0 && amounts.ivy == 0 && amounts.grime == 0) return value;
            return EffectRule.Cleanliness(value, EffectRule.Dirt(Share(Math.Max(amounts.moss, amounts.ivy)), Share(amounts.grime)),
                EffectRule.ForWall(EffectTuning.cleanStrength, IsWall(building)));
        }
    }
}
