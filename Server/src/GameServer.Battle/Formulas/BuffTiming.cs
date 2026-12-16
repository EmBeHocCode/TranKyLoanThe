using System;
using System.Linq;

namespace TranKyLoanThe.GameServer.Battle
{
    // Only independently coexisting, immediate, non-scripted state effects.
    // This is a reviewed projection. Never interpret an expression as an amount.
    public sealed class BuffRule
    {
        public int Id { get; set; }
        public int EffectState { get; set; }
        public int SameCastType { get; set; }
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
                SameCastType!=1 || EffectTrigger!=0 || Jingli is not (0 or 1) ||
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

    public sealed class BuffTiming
    {
        private readonly CombatRestrictions restrictions;
        private readonly int key;
        private readonly int skillPosition;
        public int AddedRound { get; private set; }
        public int RoundsLeft { get; private set; }
        public bool Active=>restrictions.Contains(key);

        private BuffTiming(int key,CombatRestrictions restrictions,int round,int position,int duration)
        {
            this.key=key;
            this.restrictions=restrictions;
            AddedRound=Math.Max(1,round);
            skillPosition=position;
            RoundsLeft=duration==0 ? 999 : duration;
        }

        // Caller has already checked immunity, eligibility, and the skill's before/after list.
        public static BuffTiming? TryApply(BuffRule rule,CombatRestrictions restrictions,int key,
            int round,int skillPosition,int teamRate,LuaBattleMath.BattleRoll roll)
        {
            rule.Validate();
            if (round<0 || skillPosition<0 || !restrictions.IsNew(key))
                throw new ArgumentException("Invalid buff instance.");
            // chackIsHitPercent uses <=, unlike the R_5 trigger comparison.
            if (rule.Jingli!=1 && roll(0,10000,"R_3")>teamRate) return null;
            int weight=rule.Durations.Sum(p=>p[1]);
            int draw=roll(1,weight,"R_4");
            if (draw<1 || draw>weight) throw new ArgumentOutOfRangeException(nameof(roll));
            int sum=0;
            foreach (var entry in rule.Durations)
            {
                sum+=entry[1];
                if (draw>sum) continue;
                if (rule.EffectState==163)
                    restrictions.ApplyForceDodge(key,rule.Charges,rule.Force!.Value);
                else
                    restrictions.Apply(key,rule.BanCommon!.Value,rule.BanAngry!.Value,rule.BanTrigger!.Value,0);
                return new BuffTiming(key,restrictions,round,skillPosition,entry[0]);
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
