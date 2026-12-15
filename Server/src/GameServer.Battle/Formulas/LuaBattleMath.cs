using System;
using System.Collections.Generic;

namespace TranKyLoanThe.GameServer.Battle
{
    // Isolated UnitCalculator/AttrCalculateUtil algorithms from the 1.4.4199 client.
    // Callers provide config values and the tagged RNG. These helpers do not implement a battle ruleset.
    public static class LuaBattleMath
    {
        public const int Scale = 10000;
        public delegate double Attribute(int id);
        public delegate int BattleRoll(int minimum, int maximum, string tag);

        public static bool Hit(Attribute attacker, Attribute target, Attribute skill, bool skipDodge,
            RollRule rule, BattleRoll roll, Func<bool>? forceDodge = null)
        {
            if (skipDodge) return true;
            // The adapter consumes one eligible force-dodge buff charge when this callback succeeds.
            if (forceDodge?.Invoke() == true) return false;
            double absoluteHit = attacker(216), absoluteDodge = target(217);
            if (absoluteHit > absoluteDodge &&
                roll(0, Scale, "R_11") < Clamp(absoluteHit - absoluteDodge, 0, rule.MaxAbsolutePositive))
                return true;
            if (absoluteDodge > absoluteHit &&
                roll(0, Scale, "R_13") < Clamp(absoluteDodge - absoluteHit, 0, rule.MaxAbsoluteNegative))
                return false;

            double hit = (attacker(34) + skill(7)) / rule.PositiveDivisor + attacker(81) / Scale;
            double dodge = target(37) / rule.NegativeDivisor + target(84) / Scale;
            double threshold = BoundRoll((1 + hit - dodge - target(202) / Scale + attacker(203) / Scale) * Scale, rule);
            return roll(0, Scale, "R_7") < threshold;
        }

        public static bool Critical(Attribute attacker, Attribute target, Attribute skill, bool skipCritical,
            RollRule rule, BattleRoll roll)
        {
            if (skipCritical) return false;
            double absoluteCritical = attacker(218), absoluteResistance = target(219);
            if (absoluteCritical > absoluteResistance &&
                roll(0, Scale, "R_12") < Clamp(absoluteCritical - absoluteResistance, 0, rule.MaxAbsolutePositive))
                return true;
            if (absoluteResistance > absoluteCritical &&
                roll(0, Scale, "R_14") < Clamp(absoluteResistance - absoluteCritical, 0, rule.MaxAbsoluteNegative))
                return false;

            double critical = (attacker(35) + skill(8)) / rule.PositiveDivisor + attacker(82) / Scale;
            double resistance = target(38) / rule.NegativeDivisor + target(85) / Scale;
            double threshold = BoundRoll((critical - resistance - target(204) / Scale + attacker(205) / Scale) * Scale, rule);
            return roll(0, Scale, "R_8") < threshold;
        }

        public static bool Parry(Attribute attacker, Attribute target, Attribute skill, bool skipParry,
            RollRule rule, BattleRoll roll)
        {
            if (skipParry) return false;
            double parry = target(36) / rule.PositiveDivisor + attacker(83) / Scale;
            double antiParry = (attacker(39) + skill(9)) / rule.NegativeDivisor + target(86) / Scale;
            double threshold = BoundRoll((parry - antiParry) * Scale, rule);
            return roll(0, Scale, "R_9") < threshold;
        }

        public static double SkillHeal(double skillValue, Attribute attacker, Attribute target)
        {
            double value = (skillValue + attacker(55) + target(56)) * (1 + (attacker(57) + target(58)) / Scale);
            return value >= 0 ? value : 1;
        }

        public static double BuffHeal(double skillValue, Attribute attacker, Attribute target) =>
            Math.Truncate((skillValue + attacker(55) + target(56)) * (1 + (attacker(57) + target(58)) / Scale));

        public static double AttackerPower(Attribute attacker, Attribute skill) =>
            Math.Floor((skill(11) + attacker(29)) * (1 + attacker(31) / Scale) * skill(13) / Scale + attacker(30) + skill(12));

        public static double TargetPower(Attribute target, Attribute skill) =>
            Math.Floor((skill(14) + target(29)) * (1 + target(31) / Scale) * skill(16) / Scale + target(30) + skill(15));

        public static double KillPower(Attribute attacker, Attribute skill) =>
            Math.Floor(skill(10) * (1 + attacker(31) / Scale) + attacker(30));

        public static double PhysicalDamage(double skillValue, Attribute attacker, Attribute target,
            double forceAdjust, double leadAdjust)
        {
            double force = (attacker(7) * (1 + attacker(17) / Scale) - target(7) * (1 + target(17) / Scale)) * forceAdjust;
            double lead = (attacker(6) * (1 + attacker(16) / Scale) - target(6) * (1 + target(16) / Scale)) * leadAdjust;
            double factor = Clamp(force + lead, -5000, 5000) / Scale;
            return Math.Floor(skillValue * (1 + factor) * Math.Max(1 + (attacker(43) - target(45)) / Scale, 0));
        }

        public static double SpellDamage(double skillValue, Attribute attacker, Attribute target,
            double intellectAdjust, double leadAdjust)
        {
            double intellect = (attacker(8) * (1 + attacker(18) / Scale) - target(8) * (1 + target(18) / Scale)) * intellectAdjust;
            double lead = (attacker(6) * (1 + attacker(16) / Scale) - target(6) * (1 + target(16) / Scale)) * leadAdjust;
            double factor = Clamp(intellect + lead, -5000, 5000) / Scale;
            return Math.Floor(skillValue * (1 + factor) * Math.Max(1 + (attacker(44) - target(46)) / Scale, 0));
        }

        public static double CombatPower(IEnumerable<(double RawAttribute, double Weight)> terms)
        {
            double total = 0;
            foreach (var (rawAttribute, weight) in terms)
                total += rawAttribute * weight;
            return total;
        }

        private static double Clamp(double value, double minimum, double maximum) =>
            Math.Max(minimum, Math.Min(maximum, value));

        private static double BoundRoll(double value, RollRule rule) =>
            Math.Min(Math.Max(value, rule.Minimum), rule.Maximum);
    }

    public readonly struct RollRule
    {
        public RollRule(double positiveDivisor, double negativeDivisor, double minimum, double maximum,
            double maxAbsolutePositive = 0, double maxAbsoluteNegative = 0)
        {
            PositiveDivisor = positiveDivisor;
            NegativeDivisor = negativeDivisor;
            Minimum = minimum;
            Maximum = maximum;
            MaxAbsolutePositive = maxAbsolutePositive;
            MaxAbsoluteNegative = maxAbsoluteNegative;
        }

        public double PositiveDivisor { get; }
        public double NegativeDivisor { get; }
        public double Minimum { get; }
        public double Maximum { get; }
        public double MaxAbsolutePositive { get; }
        public double MaxAbsoluteNegative { get; }
    }
}
