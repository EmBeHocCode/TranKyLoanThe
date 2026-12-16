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
        private (RoleHealth Actor,PreparedSkill Skill)? pending;
        public int Round { get; private set; }=1;
        public int Result { get; private set; }=FightConclusion.Fighting;
        public bool AwaitingCast=>pending.HasValue;

        public PveWave(IEnumerable<RoleHealth> roles,int attackTurn,int roundLimit,bool moreWaves,bool autoAttack)
        {
            if (roundLimit<1) throw new ArgumentOutOfRangeException(nameof(roundLimit));
            this.attackTurn=attackTurn;
            limit=roundLimit;
            this.moreWaves=moreWaves;
            auto=autoAttack;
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
                teams[side]??=member.Team;
                if (teams[side]!=member.Team) throw new ArgumentException("Inconsistent team shield.");
                total[side]+=member.Maximum;
                health[side]+=member.Current;
            }
            if (teams[0]==null || teams[1]==null || teams[0]==teams[1] || !total.All(double.IsFinite))
                throw new ArgumentException("Expected two distinct teams.");
            queue=new PveRoundQueue(roster.Values.Select(h=>h.Role),attackTurn);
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
            if (turn.CanAct) pending=(roster[turn.Role.Id],turn.Skill);
            return (turn.Role,turn.Skill,turn.AttackIndex,turn.CanAct);
        }

        // Null deltas represent reactions with no HP component. Reject the
        // entire target list before charging rage or mutating any health.
        public (bool Fired,double PowerDelta,(int Id,double Reported,double Applied,bool Dead)[] Hits)
            Resolve(IEnumerable<(int Id,double? Delta)> reactions,int? reducedRageCost)
        {
            var (actor,skill)=pending??throw new InvalidOperationException("No wave action.");
            var targets=reactions.ToArray();
            var ids=new HashSet<int>();
            foreach (var (id,delta) in targets)
            {
                if (!ids.Add(id) || !roster.TryGetValue(id,out var target) || target.Role.Dead ||
                    (delta.HasValue && !double.IsFinite(delta.Value)))
                    throw new ArgumentException("Invalid or duplicate wave target.");
            }
            var cast=queue.ResolveCast(targets.Length,reducedRageCost);
            pending=null;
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
