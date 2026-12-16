using System;
using System.Collections.Generic;
using System.Linq;

namespace TranKyLoanThe.GameServer.Battle
{
    // Only the branch without trigger_condition_lua and act_success_lua is supported.
    public sealed class NumericTrigger
    {
        public int Condition { get; set; }
        public int? DamageType { get; set; }
        public int? RoundLimit { get; set; }
        public int? Revive { get; set; }
        public int? Motion { get; set; }

        internal void Validate(int type)
        {
            if (type!=3 || Condition<=0 || DamageType is null or <0 || RoundLimit<0 ||
                Revive is not (0 or 1) || Motion is not (0 or 1))
                throw new ArgumentException("Incomplete numeric trigger.");
        }
    }

    public sealed class TriggerState
    {
        internal readonly int Condition, DamageType, RoundLimit;
        internal readonly bool Revive, Motion;
        public int Remaining { get; internal set; }
        public int? LastRound { get; internal set; }
        public int RoundUses { get; internal set; }
        public int AttackRound { get; internal set; }

        internal TriggerState(NumericTrigger rule,int count)
        {
            Condition=rule.Condition;
            DamageType=rule.DamageType!.Value;
            RoundLimit=rule.RoundLimit??100000;
            Revive=rule.Revive==1;
            Motion=rule.Motion==1;
            Remaining=count;
        }
    }

    // Input from the battle simulation after the buff event. The caller supplies the
    // Lua owner order, range membership and team data. No transport or client verdict.
    public sealed class TriggerOwner
    {
        public SkillSetup Skills { get; }
        public int Position { get; }
        public IReadOnlyDictionary<int,int> OpponentSuppression { get; }
        public IReadOnlyDictionary<int,int> Resistance { get; }

        public TriggerOwner(SkillSetup skills,int position,IReadOnlyDictionary<int,int> opponentSuppression,
            IReadOnlyDictionary<int,int> resistance)
        {
            Skills=skills ?? throw new ArgumentNullException(nameof(skills));
            if (position<0) throw new ArgumentOutOfRangeException(nameof(position));
            Position=position;
            OpponentSuppression=opponentSuppression ?? throw new ArgumentNullException(nameof(opponentSuppression));
            Resistance=resistance ?? throw new ArgumentNullException(nameof(resistance));
        }

        internal double Penalty(PreparedSkill skill)
        {
            if (skill.Trigger!.DamageType is <1 or >5) return 0;
            int index=(Position/5-1)*3+Position%5;
            OpponentSuppression.TryGetValue(index,out int suppression);
            Resistance.TryGetValue(skill.Id,out int resist);
            return Math.Max(0,(double)suppression-resist);
        }
    }

    public static class SkillTriggers
    {
        public delegate bool Check(TriggerOwner owner,PreparedSkill skill);

        public static IReadOnlyList<(TriggerOwner Owner,PreparedSkill Skill,bool Motion)> Collect(
            IReadOnlyList<TriggerOwner> owners,int eventId,int round,int attackRound,int? previousSkillType,
            Check causerInRange,Check buffsAllow,LuaBattleMath.BattleRoll roll)
        {
            // A scripted/unknown trigger anywhere must not consume RNG or change earlier owners.
            if (owners.Any(o=>o.Skills.Triggers.Any(s=>s.Trigger==null)))
                throw new NotSupportedException("Missing verified numeric trigger.");
            var selected=new List<(TriggerOwner Owner,List<PreparedSkill> Skills)>();
            foreach (var owner in owners)
            {
                var matches=new List<PreparedSkill>();
                foreach (var skill in owner.Skills.Triggers)
                {
                    var state=skill.Trigger!;
                    if (state.Remaining<=0 || !causerInRange(owner,skill) || state.Condition!=eventId) continue;
                    double threshold=10000-owner.Penalty(skill);
                    if (roll(0,10000,"R_5")<threshold) matches.Add(skill);
                }
                if (matches.Count>0) selected.Add((owner,matches));
            }

            // FightSkillManager rolls all candidates before checking round limits and buffs.
            var queue=new List<(TriggerOwner,PreparedSkill,bool)>();
            foreach (var (owner,matches) in selected)
            {
                foreach (var skill in matches)
                {
                    var state=skill.Trigger!;
                    if (state.LastRound!=round)
                    {
                        state.RoundUses=0;
                        state.AttackRound=0;
                    }
                    if (previousSkillType is 6 or 7 && !state.Revive) break;
                    if (state.RoundUses>=state.RoundLimit || !buffsAllow(owner,skill)) continue;
                    state.LastRound=round;
                    state.AttackRound=attackRound;
                    state.RoundUses++;
                    if (state.Remaining>0) state.Remaining--;
                    queue.Add((owner,skill,state.Motion));
                }
            }
            return queue.AsReadOnly();
        }
    }
}
