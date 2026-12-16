using System;
using System.Collections.Generic;
using System.Linq;

namespace TranKyLoanThe.GameServer.Battle
{
    // One wave of ordinary roles. Hit values come from server-side skill
    // resolution only. No input type here is an HTTP or settlement contract.
    public sealed class PveWave
    {
        private readonly Dictionary<int,RoleHealth> roster;
        private readonly int attackTurn,limit;
        private readonly bool moreWaves,auto;
        private readonly double[] total=new double[2],health=new double[2];
        private PveRoundQueue queue;
        private readonly BattleRandom? random;
        private readonly PveDamageRules? damage;
        private readonly Dictionary<int,AttackUnit> units=new Dictionary<int,AttackUnit>();
        private readonly Dictionary<PreparedSkill,TargetRule> rules=new Dictionary<PreparedSkill,TargetRule>();
        public IReadOnlyList<int>? SelectedTargets { get; private set; }
        private (RoleHealth Actor,PreparedSkill Skill)? pending;
        public int Round { get; private set; }=1;
        public int Result { get; private set; }=FightConclusion.Fighting;
        public bool AwaitingCast=>pending.HasValue;

        public PveWave(IEnumerable<RoleHealth> roles,int attackTurn,int roundLimit,bool moreWaves,bool autoAttack,
            BattleRandom? random=null,PveDamageRules? damage=null)
        {
            this.damage=damage?.Snapshot();
            if (roundLimit<1) throw new ArgumentOutOfRangeException(nameof(roundLimit));
            this.attackTurn=attackTurn;
            limit=roundLimit;
            this.moreWaves=moreWaves;
            auto=autoAttack;
            this.random=random;
            roster=roles.ToDictionary(r=>r.Role.Id);
            var teams=new TeamShield?[2];
            foreach (var member in roster.Values)
            {
                int side=member.Role.Enemy ? 1 : 0;
                if (member.Current<=0 || member.Role.Dead || member.Role.Skills.Common==null ||
                    member.Role.Skills.Triggers.Count!=0 || member.Role.Skills.Passives.Count!=0 ||
                    member.Role.Skills.Ordered.Any(s=>s.Before.Length!=0 || s.After.Length!=0) ||
                    member.Role.Skills.Ordered.Count!=(member.Role.Skills.Angry==null ? 1 : 2))
                    throw new NotSupportedException("Expected active ordinary roles with direct skills only.");
                if (damage!=null)
                {
                    if (random==null || member.Role.Unit is not {Reserve:false} unit ||
                        member.Role.Skills.Ordered.Any(s=>s.Attack==null || s.Channel==4))
                        throw new NotSupportedException("A calculated wave needs ordinary units, direct attacks and wave RNG. Revival is separate.");
                    units.Add(member.Role.Id,unit);
                }
                foreach (var skill in member.Role.Skills.Ordered)
                {
                    if (random==null && skill.Target==null) continue;
                    if (random==null || skill.Target==null || member.Role.Position>24 ||
                        member.Role.Protagonist==null || member.Role.Attributes==null)
                        throw new ArgumentException("A targeted wave requires a complete roster, selectors and wave RNG.");
                    var rule=skill.Target;
                    rule.Validate();
                    if (rule.Type!=1 || rule.Area is 7 or 8 || rule.Special==18 && rule.Number==null ||
                        rule.Area==4 && (rule.Special==21 || roster.Values.Select(m=>m.Role.Position).Distinct().Count()!=roster.Count))
                        throw new NotSupportedException("Unsupported direct selector for an ordinary PvE wave.");
                    rules[skill]=rule.Copy();
                }
                teams[side]??=member.Team;
                if (teams[side]!=member.Team) throw new ArgumentException("Inconsistent team shield.");
                total[side]+=member.Maximum;
                health[side]+=member.Current;
            }
            if (teams[0]==null || teams[1]==null || teams[0]==teams[1] || !total.All(double.IsFinite))
                throw new ArgumentException("Expected two distinct teams.");
            queue=new PveRoundQueue(roster.Values.Select(h=>h.Role),attackTurn);
        }

        private IReadOnlyList<int> Select(RoundRole caster,PreparedSkill skill)
        {
            // FightConfig uses the zero-based 5x5 position, not a formation slot.
            // Rebuild from live values before every cast so deaths, HP and rage are visible.
            var byId=new Dictionary<int,TargetRole>();
            var ids=new Dictionary<TargetRole,int>();
            foreach (var h in roster.Values)
            {
                var r=h.Role;
                if (r.Dead) continue;
                int x=5-r.Position/5, y=5-r.Position%5;
                var target=new TargetRole(r.Position,r.Enemy ? 11-x : x,y,r.Enemy,r.Protagonist!.Value,
                    false,h.Current,h.Maximum,r.Power,r.Attributes!);
                byId.Add(r.Id,target);
                ids.Add(target,r.Id);
            }
            var board=new BattleTargets(byId.Values,Array.Empty<TargetRole>(),Array.Empty<TargetRole>());
            var selected=board.Select(byId[caster.Id],rules[skill],random!.Next);
            return Array.AsReadOnly(selected.Select(r=>ids[r]).ToArray());
        }

        public double HealthPercent(bool enemy)
        {
            int side=enemy ? 1 : 0;
            return health[side]/total[side]*100;
        }

        private int Evaluate(bool boundary)
        {
            int allies=0,enemies=0;
            foreach (var member in roster.Values)
                if (!member.Role.Dead)
                {
                    if (member.Role.Enemy) enemies++;
                    else allies++;
                }
            return FightConclusion.Evaluate(allies,enemies,0,Round,limit,boundary,moreWaves,0,0,false,attackTurn);
        }

        // A skipped turn is observable. It must not be silently retried as a cast.
        public (RoundRole Actor,PreparedSkill Skill,int AttackIndex,bool CanAct)? Next()
        {
            if (AwaitingCast) throw new InvalidOperationException("Unresolved wave action.");
            if (Result!=FightConclusion.Fighting) return null;
            queue.QueueRage(auto,HealthPercent(false),HealthPercent(true));
            if (queue.Count==0)
            {
                Result=Evaluate(true);
                if (Result!=FightConclusion.Fighting) return null;
                Round++;
                var active=roster.Values.Where(r=>!r.Role.Dead).ToArray();
                foreach (var member in active) member.Gild.BeginRound(Round);
                queue=new PveRoundQueue(active.Select(r=>r.Role),attackTurn);
                queue.QueueRage(auto,HealthPercent(false),HealthPercent(true));
            }
            var turn=queue.Next();
            if (turn.CanAct)
            {
                if (random!=null) SelectedTargets=Select(turn.Role,turn.Skill);
                pending=(roster[turn.Role.Id],turn.Skill);
            }
            return (turn.Role,turn.Skill,turn.AttackIndex,turn.CanAct);
        }

        // Null deltas represent reactions with no HP component. Reject the
        // entire target list before charging rage or mutating any health.
        public (bool Fired,double PowerDelta,(int Id,double Reported,double Applied,bool Dead)[] Hits)
            Resolve(IEnumerable<(int Id,double? Delta)> reactions,int? reducedRageCost)
        {
            if (damage!=null) throw new InvalidOperationException("A calculated wave cannot accept external deltas.");
            return Apply(reactions,reducedRageCost);
        }

        // One server-side cast. Calculate every reaction against the pre-hit
        // roster, then apply HP, aggregate drain and finally rage in Lua order.
        public (bool Fired,double CostDelta,double ActorGain,double Drain,
            (int Id,AttackReaction Reaction,double Applied,double PowerDelta)[] Hits) ResolveDirect()
        {
            var (actor,skill)=pending??throw new InvalidOperationException("No wave action.");
            if (damage==null || random==null || SelectedTargets==null)
                throw new InvalidOperationException("No damage configuration bound to this wave.");
            var ids=SelectedTargets;
            var role=actor.Role;
            var source=units[role.Id];
            if (ids.Count==0 || !role.Restrictions.Allows(role.Skills,skill))
            {
                Apply(ids.Select(id=>(id,(double?)null)),null);
                return (false,0,0,0,Array.Empty<(int,AttackReaction,double,double)>());
            }
            var hits=new (int Id,AttackReaction Reaction,double Applied,double PowerDelta)[ids.Count];
            var changes=new (int Id,double? Delta)[ids.Count];
            double drain=0,previous=0;
            for (int i=0;i<ids.Count;i++)
            {
                int id=ids[i];
                var r=PveAttack.Determine(source,units[id],skill,damage,ids.Count,random,roster[id].Role.Restrictions);
                // Mental damage survives a dodge. Ordinary misses never reach changeHealth.
                double? delta=r.Hit || skill.Channel==6 && r.Damage>0 ? r.Cure-r.Damage : null;
                changes[i]=(id,delta);
                hits[i]=(id,r,0,0);
                drain+=r.Vampirism;
                previous+=delta??0;
            }
            var cast=Apply(changes,null);
            if (skill.Channel is 1 or 2) units[role.Id]=source.WithLastDamage(Math.Abs(previous));
            double healing=0;
            if (drain!=0 && !role.Dead)
            {
                healing=actor.Change(drain,null,false,false).Applied;
                health[role.Enemy ? 1 : 0]+=healing;
                if (actor.CheckDeath()) Result=Evaluate(false);
            }
            // handleFinalBuffer applies actor rage once, before triggerAttackOverEvents
            // writes killPower into the report. Do not pay it a second time.
            double gain=role.ChangePower(hits[0].Reaction.ActorPower,false);
            int applied=0;
            for (int i=0;i<hits.Length;i++)
            {
                var target=roster[ids[i]].Role;
                if (changes[i].Delta.HasValue) hits[i].Applied=cast.Hits[applied++].Applied;
                if (!target.Dead && (i==0 || skill.Attack!.Special==0))
                    hits[i].PowerDelta=target.ChangePower(hits[i].Reaction.TargetPower,false);
            }
            return (cast.Fired,cast.PowerDelta,gain,healing,hits);
        }

        private (bool Fired,double PowerDelta,(int Id,double Reported,double Applied,bool Dead)[] Hits)
            Apply(IEnumerable<(int Id,double? Delta)> reactions,int? reducedRageCost)
        {
            var (actor,skill)=pending??throw new InvalidOperationException("No wave action.");
            var targets=reactions.ToArray();
            if (SelectedTargets!=null && !SelectedTargets.SequenceEqual(targets.Select(t=>t.Id)))
                throw new ArgumentException("Reactions do not match the selected target order.");
            var ids=new HashSet<int>();
            foreach (var (id,delta) in targets)
            {
                if (!ids.Add(id) || !roster.TryGetValue(id,out var target) || target.Role.Dead ||
                    (delta.HasValue && !double.IsFinite(delta.Value)))
                    throw new ArgumentException("Invalid or duplicate wave target.");
            }
            var cast=queue.ResolveCast(targets.Length,reducedRageCost);
            pending=null;
            SelectedTargets=null;
            var hits=new List<(int,double,double,bool)>();
            if (cast.Fired)
            {
                foreach (var member in roster.Values)
                    if (!member.Role.Dead) member.BeginActiveSkill(actor.Role.Id);
                foreach (var (id,delta) in targets)
                {
                    if (!delta.HasValue) continue;
                    var target=roster[id];
                    var change=target.Change(delta.Value,actor,false,false,skillId:skill.Id);
                    health[target.Role.Enemy ? 1 : 0]+=change.Applied;
                    hits.Add((id,change.Reported,change.Applied,target.CheckDeath()));
                }
            }
            Result=Evaluate(false);
            return (cast.Fired,cast.PowerDelta,hits.ToArray());
        }
    }
}
