using System;
using System.Collections.Generic;
using System.Linq;

namespace TranKyLoanThe.GameServer.Battle
{
    // FightRole, unrestricted absorption and numeric effects 139 and 141.
    // Each instance represents one role in one wave, starting at round 1.
    public sealed class GildedEnergy
    {
        private readonly Dictionary<int,(int State,double Rate)> buffs=new Dictionary<int,(int,double)>();
        private int round=1,lastCaster,lastSkill,limitRound,ignoreCount;
        private double? limit,ignore;
        private bool broken;
        public double Maximum { get; }
        public double Current { get; private set; }
        public double RoundUsage { get; private set; }
        public int RemainingTriggers { get; private set; }=100;
        public bool Protected { get; private set; }

        public GildedEnergy(double current,double maximum)
        {
            if (!double.IsFinite(current) || !double.IsFinite(maximum) || current<0 || current>maximum)
                throw new ArgumentException("Invalid gilded energy snapshot.");
            Current=current;
            Maximum=maximum;
        }

        // Single-run instances only. The source uses the most recently applied
        // or removed ignore rate multiplied by the remaining count.
        public void Add(int instance,int state,int value)
        {
            if (instance<=0 || state is not (139 or 141) || value<0 || buffs.ContainsKey(instance))
                throw new ArgumentException("Unsupported or duplicate energy effect.");
            double rate=value/10000d;
            buffs.Add(instance,(state,rate));
            if (state==139) limit=limit.HasValue ? Math.Min(1,Math.Min(rate,limit.Value)) : rate;
            else ignore=rate*(++ignoreCount);
        }

        public bool Remove(int instance)
        {
            if (!buffs.Remove(instance,out var item)) return false;
            if (item.State==139) limit=buffs.Values.Where(x=>x.State==139).Select(x=>(double?)x.Rate).Min();
            else ignore=--ignoreCount>0 ? item.Rate*ignoreCount : (double?)null;
            return true;
        }

        public void BeginRound(int number)
        {
            if (number<=round) throw new ArgumentOutOfRangeException(nameof(number));
            round=number;
            RoundUsage=0;
            lastCaster=0;
            broken=false;
        }

        internal void BeginActiveSkill(int caster)
        {
            if (caster<=0) throw new ArgumentOutOfRangeException(nameof(caster));
            if (lastCaster!=caster) broken=false;
            lastCaster=caster;
        }

        internal void ObserveHit(int? skill)
        {
            if (!skill.HasValue) return;
            if (skill<=0) throw new ArgumentOutOfRangeException(nameof(skill));
            if (lastSkill!=skill && limitRound!=round) Protected=false;
            lastSkill=skill.Value;
        }

        internal double Absorb(double delta,GildedEnergy? attacker)
        {
            if (Maximum<=0) return delta;
            if (delta>=0) return Math.Truncate(delta);
            if (Current<=0) return Protected || broken ? 0 : Math.Truncate(delta);
            if (limit.HasValue)
            {
                // Once triggered, changeGildedEnergyPower calls getHasGildedIgnore
                // without the attacker. Only the threshold hit sees effect 141.
                if (Protected) return 0;
                double left=Math.Abs(Maximum*limit.Value-RoundUsage);
                if (-delta>=left && Current>=left && RemainingTriggers>0)
                {
                    RoundUsage+=Current;
                    RemainingTriggers--;
                    Protected=true;
                    limitRound=round;
                    double cost=-left;
                    double overflow=0;
                    if (attacker?.ignore is double rate)
                    {
                        double damage=Math.Truncate((delta+left)*Math.Min(rate,1));
                        double spent=Math.Min(Current,-damage);
                        RoundUsage+=spent;
                        if (damage+Current<=0) { broken=true; overflow=damage+Current; }
                        // The helper returns the updated cumulative cost, which
                        // getLeftGildEnergy adds to the original cost again.
                        cost+=cost-spent;
                    }
                    Current+=Math.Truncate(cost);
                    return Math.Truncate(overflow);
                }
            }
            double used=Math.Min(-delta,Current);
            if (-delta>Current) broken=true;
            RoundUsage+=used;
            Current-=limit.HasValue ? Math.Truncate(used) : used;
            return 0;
        }
    }
}
