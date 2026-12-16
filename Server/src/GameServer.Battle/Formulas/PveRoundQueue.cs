using System;
using System.Collections.Generic;
using System.Linq;

namespace TranKyLoanThe.GameServer.Battle
{
    // A snapshot of one ordinary PvE role. Skill levels and channels must be
    // supplied by the server. A display team alone cannot start a round.
    public sealed class RoundRole
    {
        public int Id { get; }
        public int Position { get; }
        public bool Enemy { get; }
        public SkillSetup Skills { get; }
        public CombatRestrictions Restrictions { get; }
        public int RageLimit { get; }
        public double RageBase { get; }
        public bool Dead { get; set; }
        public double Power { get; private set; }
        public bool? Protagonist { get; }
        public LuaBattleMath.Attribute? Attributes { get; }
        public AttackUnit? Unit { get; }

        public RoundRole(int id,int position,bool enemy,SkillSetup skills,CombatRestrictions restrictions,
            double power,double rageBase,int? rageLimit,AttackUnit unit)
            :this(id,position,enemy,skills,restrictions,power,rageBase,rageLimit,unit.Protagonist,unit.Attr)
        {
            Unit=unit;
        }

        public RoundRole(int id,int position,bool enemy,SkillSetup skills,CombatRestrictions restrictions,
            double power,double rageBase,int? rageLimit,bool? protagonist=null,LuaBattleMath.Attribute? attributes=null)
        {
            if (id<=0 || position<0 || rageLimit<0) throw new ArgumentException("Invalid round role.");
            Skills=skills??throw new ArgumentNullException(nameof(skills));
            Restrictions=restrictions??throw new ArgumentNullException(nameof(restrictions));
            if (skills.Angry!=null && (skills.Common==null || skills.Angry.Channel==null || skills.Angry.RageCost==null))
                throw new NotSupportedException("Rage dispatch requires a common attack and known cost and channel.");
            if (!double.IsFinite(power) || !double.IsFinite(rageBase) || power<0 || power>rageBase)
                throw new ArgumentException("Invalid initial power or rage base.");
            Id=id;
            Position=position;
            Enemy=enemy;
            Power=power;
            RageBase=rageBase;
            RageLimit=rageLimit??1;
            Protagonist=protagonist;
            Attributes=attributes;
        }

        public double ChangePower(double delta,bool gainBlocked)
        {
            if (!double.IsFinite(delta)) throw new ArgumentOutOfRangeException(nameof(delta));
            if (delta>0 && gainBlocked) return 0;
            if (Power+delta<RageBase) Power+=delta;
            else { delta=RageBase-Power; Power=RageBase; }
            if (Power<0) { delta-=Power; Power=0; }
            return delta;
        }
    }

    // One ordinary PvE round between trigger callbacks. An empty queue is
    // not evidence of a victory. The caller owns targeting and damage.
    public sealed class PveRoundQueue
    {
        private sealed class Entry
        {
            public readonly RoundRole Role;
            public int Index,Remaining;
            public bool Waiting;
            public Entry(RoundRole role) { Role=role; Remaining=role.RageLimit; }
        }

        private readonly Entry[] first,second;
        private readonly List<Entry> normal=new List<Entry>();
        private readonly List<Entry> rage=new List<Entry>();
        private (Entry Entry,PreparedSkill Skill)? pending;
        public int Count=>normal.Count+rage.Count;

        public PveRoundQueue(IEnumerable<RoundRole> roles,int attackTurn)
        {
            if (attackTurn is not (1 or 2)) throw new ArgumentOutOfRangeException(nameof(attackTurn));
            var entries=roles.Select(r=>new Entry(r)).ToArray();
            if (entries.Any(e=>e.Role.Dead) || entries.Select(e=>e.Role.Id).Distinct().Count()!=entries.Length ||
                entries.Select(e=>(e.Role.Enemy,e.Role.Position)).Distinct().Count()!=entries.Length)
                throw new ArgumentException("Expected distinct, active roles.");
            Entry[] Side(bool enemy)=>entries.Where(e=>e.Role.Enemy==enemy).OrderBy(e=>e.Role.Position).ToArray();
            first=Side(attackTurn==2);
            second=Side(attackTurn!=2);
            // fightRound interleaves by original position rank, then skips missing attacks.
            foreach (var entry in Interleave(first,second))
            {
                if (entry.Role.Skills.Common==null) continue;
                normal.Add(entry);
                entry.Index=normal.Count;
            }
        }

        private static IEnumerable<Entry> Interleave(Entry[] a,Entry[] b)
        {
            for (int i=0;i<Math.Max(a.Length,b.Length);i++)
            {
                if (i<a.Length) yield return a[i];
                if (i<b.Length) yield return b[i];
            }
        }

        private static bool CanFire(Entry e,PreparedSkill skill)=>e.Role.Restrictions.Allows(e.Role.Skills,skill)
            && (skill!=e.Role.Skills.Angry || e.Role.Power>=100);

        // Called only at the corresponding FightSkillManager.getFireHero boundary.
        public void QueueRage(bool autoAttack,double allyHealthPercent,double enemyHealthPercent)
        {
            if (!double.IsFinite(allyHealthPercent) || !double.IsFinite(enemyHealthPercent))
                throw new ArgumentException("Missing team health.");
            bool Ready(Entry e)
            {
                var r=e.Role;
                return !r.Dead && !e.Waiting && e.Remaining>0 && r.Skills.Angry!=null &&
                    (r.Skills.Angry.Channel!=3 || (r.Enemy ? enemyHealthPercent : allyHealthPercent)<=80) &&
                    CanFire(e,r.Skills.Angry);
            }
            // Here the lists are filtered before interleaving, unlike common attacks.
            foreach (var entry in Interleave(first.Where(Ready).ToArray(),second.Where(Ready).ToArray()))
            {
                if (!autoAttack && !entry.Role.Enemy) continue;
                entry.Waiting=true;
                rage.Add(entry);
            }
        }

        public void RemoveInvalidRage()
        {
            for (int i=rage.Count-1;i>=0;i--)
            {
                var e=rage[i];
                if (CanFire(e,e.Role.Skills.Angry!)) continue;
                e.Waiting=false;
                rage.RemoveAt(i);
            }
        }

        public RoundRole? Peek()=>rage.Count>0 ? rage[0].Role : normal.Count>0 ? normal[0].Role : null;

        public (RoundRole Role,PreparedSkill Skill,int AttackIndex,int Remaining,bool CanAct) Next()
        {
            if (Count==0) throw new InvalidOperationException("Round queue is empty.");
            if (pending.HasValue) throw new InvalidOperationException("Resolve the current cast first.");
            bool angry=rage.Count>0;
            var queue=angry ? rage : normal;
            var current=queue[0];
            queue.RemoveAt(0);
            var role=current.Role;
            var skill=(angry ? role.Skills.Angry : role.Skills.Common)!;
            bool allowed=!role.Dead && CanFire(current,skill);
            if (!allowed) current.Waiting=false;
            else pending=(current,skill);
            if (allowed && angry) current.Remaining--;
            if (role.Dead && !angry) ReorderAfterDeath(role.Enemy);
            return (role,skill,current.Index,current.Remaining,allowed);
        }

        // sentSkill checks the buff gates again after targeting. Count the use
        // at dispatch, but charge only when a cast can actually fire.
        public (bool Fired,double PowerDelta) ResolveCast(int targetCount,int? reducedRageCost)
        {
            if (targetCount<0 || reducedRageCost<0) throw new ArgumentException("Invalid cast input.");
            var (entry,skill)=pending??throw new InvalidOperationException("No active cast.");
            var role=entry.Role;
            bool fired=targetCount>0 && role.Restrictions.Allows(role.Skills,skill);
            double delta=0;
            if (fired && skill==role.Skills.Angry)
            {
                int cost=skill.RageCost!.Value;
                delta=role.ChangePower(-Math.Min(cost,reducedRageCost??cost),false);
            }
            entry.Waiting=false;
            pending=null;
            return (fired,delta);
        }

        private void ReorderAfterDeath(bool enemy)
        {
            if (normal.Count<2 || normal[0].Role.Enemy==enemy) return;
            for (int i=0;i+1<normal.Count;i+=2)
            {
                var a=normal[i];
                var b=normal[i+1];
                if (a.Role.Enemy==b.Role.Enemy) break;
                normal[i]=b;
                normal[i+1]=a;
                // 4199 reSortnomalSkillQueue leaves BOTH indices at the first
                // value. tempHero aliases a. Reassigning b's old index changes replays.
                b.Index=a.Index;
            }
        }
    }
}
