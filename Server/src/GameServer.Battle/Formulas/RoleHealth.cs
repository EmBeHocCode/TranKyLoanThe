using System;
using System.Collections.Generic;

namespace TranKyLoanThe.GameServer.Battle
{
    // One shared all_shield balance per side. The remaining overflow and
    // the updated balance are floored separately in FightTeamAttrManager.
    public sealed class TeamShield
    {
        public double Amount { get; private set; }
        public TeamShield(double amount)
        {
            if (!double.IsFinite(amount) || amount<0) throw new ArgumentOutOfRangeException(nameof(amount));
            Amount=amount;
        }

        internal double Absorb(double delta)
        {
            if (delta>=0 || Amount==0) return delta;
            double balance=Amount+delta;
            Amount=Math.Floor(Math.Max(0,balance));
            return Math.Floor(Math.Min(0,balance));
        }
    }

    [Flags]
    public enum HealthState
    {
        None=0,Super=1,Bless=2,Curse=4,BanDamage=8,BanHeal=16,PreventBypass=32,
        IgnorePersonalShield=64,Undead=128
    }

    // changeHealth returns the value before lethal protection and HP bounds.
    // Call CheckDeath at the combat boundary, not during the pre-death event.
    public sealed class RoleHealth
    {
        private readonly LinkedList<double> shields=new LinkedList<double>();
        private readonly TeamShield team;
        private readonly RoundRole role;
        public RoundRole Role=>role;
        internal TeamShield Team=>team;
        public double Current { get; private set; }
        public double Maximum { get; }
        public double DamageReceived { get; private set; }
        public double DamageDealt { get; private set; }
        public double HealingDone { get; private set; }
        public GildedEnergy Gild { get; }
        public double Energy=>Gild.Current;
        public IReadOnlyCollection<double> Shields=>new List<double>(shields);
        public HealthState State { get; set; }
        private double? damageLimit,healLimit;
        public double? DamageLimit { get=>damageLimit; set=>damageLimit=CheckedLimit(value); }
        public double? HealLimit { get=>healLimit; set=>healLimit=CheckedLimit(value); }

        private static double? CheckedLimit(double? value)=>
            value.HasValue && (value.Value<0 || !double.IsFinite(value.Value))
                ? throw new ArgumentOutOfRangeException(nameof(value)) : value;

        public RoleHealth(RoundRole role,TeamShield team,double hp,double maxHp,double energy,double maxEnergy)
        {
            if (!double.IsFinite(hp) || !double.IsFinite(maxHp) || maxHp<=0 || hp<0 || hp>maxHp)
                throw new ArgumentException("Invalid health snapshot.");
            this.role=role??throw new ArgumentNullException(nameof(role));
            this.team=team??throw new ArgumentNullException(nameof(team));
            Current=hp;
            Maximum=maxHp;
            Gild=new GildedEnergy(energy,maxEnergy);
        }

        public void AddShield(double amount)
        {
            if (!double.IsFinite(amount) || amount<=0) throw new ArgumentOutOfRangeException(nameof(amount));
            shields.AddLast(amount);
        }

        // Called for all active roles at resetHeroTrigerCurSkill, including
        // those that were not hit by the previous attack.
        public void BeginActiveSkill(int caster)=>Gild.BeginActiveSkill(caster);

        private double Absorb(double delta,RoleHealth? source)
        {
            delta=team.Absorb(delta);
            if (!Has(HealthState.IgnorePersonalShield))
            {
                while (delta<0 && shields.First is { } first)
                {
                    double left=first.Value+delta;
                    if (left<=0) { delta=left; shields.RemoveFirst(); continue; }
                    first.Value=left;
                    delta=0;
                }
            }
            return Gild.Absorb(delta,source?.Gild);
        }

        private bool Has(HealthState flag)=>(State&flag)!=0;

        public (double Reported,double Applied,bool Lethal) Change(double delta,RoleHealth? source,
            bool ignoreSuper,bool jumpSuperCheck,Action<RoleHealth>? beforeDeath=null,int? skillId=null)
        {
            if (!double.IsFinite(delta)) throw new ArgumentException("Invalid health change.");
            if (role.Dead) throw new InvalidOperationException("Revival requires a separate effect.");
            Gild.ObserveHit(skillId);
            if (delta<0 && DamageLimit is double damage) delta=Math.Max(delta,-damage);
            if (delta>0 && HealLimit is double heal) delta=Math.Min(delta,heal);
            bool bypass=source!=null && ignoreSuper && !jumpSuperCheck;
            if (delta<0 && Has(HealthState.Super) && !bypass) return default;
            if (delta<0 && Has(HealthState.Bless)) delta=-delta;
            if (delta>0 && Has(HealthState.Curse)) delta=-delta;
            if (delta<0 && Has(HealthState.BanDamage) && (!bypass || Has(HealthState.PreventBypass))) return default;
            if (delta>0 && Has(HealthState.BanHeal)) return default;

            if (delta<0)
            {
                DamageReceived-=delta;
                if (source!=null) source.DamageDealt-=delta;
            }
            else if (source!=null) source.HealingDone+=delta;

            delta=Absorb(delta,source);
            double reported=delta;
            bool lethal=delta<0 && Current+delta<=0;
            if (lethal) beforeDeath?.Invoke(this);
            if (delta<0 && Has(HealthState.Undead) && Current+delta<=0) delta=1-Current;
            Current+=delta;
            if (Current<0) { delta-=Current; Current=0; }
            else if (Current>Maximum) { delta=delta-Current+Maximum; Current=Maximum; }
            return (reported,delta,lethal);
        }

        public bool CheckDeath()
        {
            if (Current<=0) role.Dead=true;
            return role.Dead;
        }
    }
}
