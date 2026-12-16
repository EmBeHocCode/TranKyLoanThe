using System;
using System.Collections.Generic;
using System.Linq;

namespace TranKyLoanThe.GameServer.Battle
{
    // Only immediate, non-scripted state effects.
    // This is a reviewed projection. Never interpret an expression as an amount.
    public sealed class BuffRule
    {
        public int Id { get; set; }
        public int EffectState { get; set; }
        public int SameCastType { get; set; }
        public int? Prototype { get; set; }
        public int? Priority { get; set; }
        public int? BaseCount { get; set; }
        public int? Limit { get; set; }
        public int? Type { get; set; }
        public int? SpecialImmune { get; set; }
        public int? EffectTrigger { get; set; }
        public int? BanCommon { get; set; }
        public int? BanAngry { get; set; }
        public int? BanTrigger { get; set; }
        public int? Force { get; set; }
        public int? Charges { get; set; }
        public int? Unlimited { get; set; }
        public int? Jingli { get; set; }
        public int[][] Durations { get; set; } = null!;

        public void Validate()
        {
            // These basic states use the default BasicBuff dispatch in BuffManager.
            // 163 has its own handler. Other handlers are not implied by an existing ID.
            if (Id<=0 || EffectState is not (1 or 4 or 5 or 9 or 10 or 13 or 163) ||
                SameCastType is <1 or >5 || EffectTrigger!=0 || Jingli is not (0 or 1) ||
                Prototype<=0 || BaseCount<0 || Type<0 || SpecialImmune<0 ||
                SameCastType==2 && (Prototype==null || BaseCount==null) ||
                SameCastType==3 && BaseCount==null ||
                SameCastType==4 && Limit is not >0 ||
                BanCommon is null or <0 || BanAngry is null or <0 || BanTrigger is null or <0 ||
                Force is null or <0 || Durations is not {Length:>0} ||
                Durations.Any(p=>p==null || p.Length!=2 || p[0]<0 || p[1]<0) ||
                Durations.Sum(p=>(long)p[1]) is <1 or >int.MaxValue)
                throw new ArgumentException("Unsupported state buff projection.");
            if (EffectState==163)
            {
                if (BanCommon!=0 || BanAngry!=0 || BanTrigger!=0 || Unlimited is not (0 or 1) ||
                    (Unlimited==1)!=(Charges==null) || Charges<0)
                    throw new ArgumentException("Ambiguous force dodge limit.");
            }
            else if (Charges!=null || Unlimited!=null || Force!=0 || (BanCommon==0 && BanAngry==0 && BanTrigger==0))
                throw new ArgumentException("Expected a basic attack restriction.");
        }
    }

    // Snapshot of the lists queried by BuffManager.chackIsimmune. A finite
    // immunity source must first be handled by a manager that can consume it.
    public sealed class BuffImmunity
    {
        public bool BlocksBuffs { get; set; }
        public bool BlocksDebuffs { get; set; }
        public HashSet<int> States { get; } = new HashSet<int>();
        public HashSet<int> BuffIds { get; } = new HashSet<int>();
        public HashSet<int> InnateStates { get; } = new HashSet<int>();

        public bool Blocks(BuffRule rule)
        {
            if ((BlocksBuffs || BlocksDebuffs) && rule.Type==null ||
                States.Count>0 && rule.SpecialImmune==null)
                throw new NotSupportedException("Missing buff immunity metadata.");
            return rule.Type==2 && BlocksDebuffs || rule.Type==1 && BlocksBuffs ||
                States.Contains(rule.EffectState) || rule.SpecialImmune is >0 && States.Contains(rule.SpecialImmune.Value) ||
                BuffIds.Contains(rule.Id) || InnateStates.Contains(rule.EffectState);
        }
    }

    public sealed class BuffTiming
    {
        private readonly CombatRestrictions restrictions;
        private readonly int key;
        private readonly int skillPosition;
        private readonly int initialDuration;
        private readonly int? prototype;
        private readonly int priority;
        public int Key=>key;
        public int BuffId { get; }
        public int? Count { get; private set; }
        public int AddedRound { get; private set; }
        public int RoundsLeft { get; private set; }
        public bool Active=>restrictions.Contains(key);

        private BuffTiming(BuffRule rule,int key,CombatRestrictions restrictions,int round,int position,int duration)
        {
            BuffId=rule.Id;
            prototype=rule.Prototype;
            priority=rule.Priority??0;
            Count=rule.BaseCount;
            this.key=key;
            this.restrictions=restrictions;
            AddedRound=Math.Max(1,round);
            skillPosition=position;
            initialDuration=RoundsLeft=duration==0 ? 999 : duration;
        }

        // A null immunity snapshot means the caller has already resolved immunity.
        // The key must be fresh. A miss, rejected replacement or exhausted effect
        // returns null. Extending an existing effect returns that same instance.
        public static BuffTiming? TryApply(BuffRule rule,CombatRestrictions restrictions,int key,
            int round,int skillPosition,int teamRate,LuaBattleMath.BattleRoll roll,BuffImmunity? immunity=null)
        {
            rule.Validate();
            if (round<0 || skillPosition<0 || !restrictions.IsNew(key))
                throw new ArgumentException("Invalid buff instance.");
            if (immunity?.Blocks(rule)==true) return null;
            var current=restrictions.Timings.Values;
            if (rule.SameCastType==2 && current.Any(t=>t.prototype==null))
                throw new NotSupportedException("Cannot compare unknown buff prototypes.");
            // chackIsHitPercent uses <=, unlike the R_5 trigger comparison.
            if (rule.Jingli!=1 && roll(0,10000,"R_3")>teamRate) return null;
            BuffTiming? replace=null;
            var matching=current.Where(t=>t.BuffId==rule.Id).ToArray();
            if (rule.SameCastType==2)
            {
                replace=current.Where(t=>t.prototype==rule.Prototype)
                    .OrderBy(t=>t.priority).ThenByDescending(t=>t.key).FirstOrDefault();
                if (replace!=null && replace.priority>(rule.Priority??0)) return null;
                if (replace!=null && replace.priority==(rule.Priority??0) && replace.Count==null)
                    throw new NotSupportedException("Cannot compare unknown buff counts.");
            }
            else if (rule.SameCastType is 3 or 5 && matching.Length>0)
            {
                var existing=matching.Single();
                if (rule.SameCastType==3)
                {
                    existing.Count=checked((existing.Count??throw new NotSupportedException("Missing buff count."))+1);
                    existing.RoundsLeft=existing.initialDuration;
                }
                else existing.RoundsLeft=checked(existing.RoundsLeft+1);
                if (existing.initialDuration==1) existing.RoundsLeft=2;
                return existing;
            }
            else if (rule.SameCastType==4 && matching.Length>=rule.Limit)
                replace=matching.OrderBy(t=>t.RoundsLeft).ThenBy(t=>t.key).First();
            int weight=rule.Durations.Sum(p=>p[1]);
            int draw=roll(1,weight,"R_4");
            if (draw<1 || draw>weight) throw new ArgumentOutOfRangeException(nameof(roll));
            int sum=0;
            foreach (var entry in rule.Durations)
            {
                sum+=entry[1];
                if (draw>sum) continue;
                var candidate=new BuffTiming(rule,key,restrictions,round,skillPosition,entry[0]);
                if (replace!=null)
                {
                    if (rule.SameCastType==2 && replace.priority==candidate.priority &&
                        (long)replace.Count!.Value*replace.RoundsLeft>(long)candidate.Count!.Value*candidate.RoundsLeft)
                        return null;
                    if (rule.SameCastType==4 && replace.RoundsLeft>=candidate.RoundsLeft) return null;
                    restrictions.Remove(replace.key);
                }
                if (rule.EffectState==163)
                    restrictions.ApplyForceDodge(key,rule.Charges,rule.Force!.Value);
                else
                    restrictions.Apply(key,rule.BanCommon!.Value,rule.BanAngry!.Value,rule.BanTrigger!.Value,0);
                restrictions.Timings.Add(key,candidate);
                return candidate;
            }
            throw new InvalidOperationException("Invalid buff duration.");
        }

        public void Advance(int round,int position)
        {
            if (!Active || ((long)round-AddedRound)*50+position-skillPosition<50) return;
            // One tick per call, including a jump of multiple rounds.
            AddedRound++;
            if (--RoundsLeft<=0) restrictions.Remove(key);
        }
    }
}
