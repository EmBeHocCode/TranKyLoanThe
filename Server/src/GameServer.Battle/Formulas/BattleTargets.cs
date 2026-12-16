using System;
using System.Collections.Generic;
using System.Linq;
using static TranKyLoanThe.GameServer.Battle.LuaBattleMath;

namespace TranKyLoanThe.GameServer.Battle
{
    // A rule used by FightTargetsSelecter without a motion or a skill target override.
    public sealed class TargetRule
    {
        public int Id { get; set; }
        public int Type { get; set; }
        public int Area { get; set; }
        public int? Special { get; set; }
        public int? Number { get; set; }
        public int? RemoveCaster { get; set; }
        public int[] Range { get; set; } = null!;

        internal TargetRule Copy()=>new TargetRule { Id=Id,Type=Type,Area=Area,Special=Special,
            Number=Number,RemoveCaster=RemoveCaster,Range=(int[])Range.Clone() };

        public void Validate()
        {
            if (Id<=0 || Type is not (1 or 2) || Area is not (1 or 2 or 3 or 4 or 7 or 8 or 9 or 10) ||
                Special is <0 or >21 || Number<0 || RemoveCaster is not (0 or 1) ||
                Range==null || Range.Length is not (0 or 81) || Range.Any(n=>n is not (0 or 1)))
                throw new ArgumentException("Invalid or unsupported targeting rule.");
        }
    }

    // Identity is the role object, not the team, template ID or grid position.
    public sealed class TargetRole
    {
        public int Position { get; }
        public int X { get; }
        public int Y { get; }
        public bool Enemy { get; }
        public bool Protagonist { get; }
        public bool Counsellor { get; }
        public double Health { get; }
        public double BaseHealth { get; }
        public double Power { get; }
        public LuaBattleMath.Attribute Attr { get; }

        public TargetRole(int position,int x,int y,bool enemy,bool protagonist,bool counsellor,
            double health,double baseHealth,double power,LuaBattleMath.Attribute attr)
        {
            if (position<0 || !double.IsFinite(health) || !double.IsFinite(baseHealth) ||
                baseHealth<=0 || !double.IsFinite(power)) throw new ArgumentException("Invalid targeting state.");
            Position=position;
            X=x;
            Y=y;
            Enemy=enemy;
            Protagonist=protagonist;
            Counsellor=counsellor;
            Health=health;
            BaseHealth=baseHealth;
            Power=power;
            Attr=attr??throw new ArgumentNullException(nameof(attr));
        }

        internal double Score(int special) => special switch
        {
            1 or 2=>Health/BaseHealth*100,
            3 or 4=>Power,
            11 or 12=>Attr(9)*(1+Attr(19)/10000)+Attr(109),
            13 or 14=>Attr(114)+Attr(115)+Attr(4)*(1+Attr(14)/10000)+Attr(5)*(1+Attr(15)/10000),
            15 or 16 or 20=>Health,
            _=>throw new ArgumentOutOfRangeException(nameof(special))
        };
    }

    public sealed class BattleTargets
    {
        private readonly TargetRole[] live,dead,counsellors;

        public BattleTargets(IEnumerable<TargetRole> live,IEnumerable<TargetRole> dead,IEnumerable<TargetRole> counsellors)
        {
            this.live=live.ToArray();
            this.dead=dead.ToArray();
            this.counsellors=counsellors.ToArray();
            if (this.counsellors.Any(r=>!r.Counsellor) || this.live.Intersect(this.dead).Any())
                throw new ArgumentException("Invalid role collections.");
        }

        public IReadOnlyList<TargetRole> Select(TargetRole caster,TargetRule rule,BattleRoll roll)
        {
            rule.Validate();
            var team=rule.Type==1 ? live : dead;
            bool Same(TargetRole r)=>r.Enemy==caster.Enemy;
            IEnumerable<TargetRole> choices=rule.Area switch
            {
                1=>new[]{caster},
                2=>team.Where(Same),
                3=>team.Where(r=>!Same(r)),
                4=>team,
                7 or 8 when rule.Id!=101=>counsellors.Where(r=>Same(r)==(rule.Area==7)),
                9 or 10=>team.Where(r=>Same(r)==(rule.Area==9)),
                _=>Array.Empty<TargetRole>()
            };
            if (rule.Area is 9 or 10)
                choices=choices.Any(r=>r.Protagonist) ? choices.Where(r=>r.Protagonist) :
                    choices.OrderBy(r=>r.Position).Take(1);
            var candidates=choices.ToList();
            if (rule.Id!=101 && rule.Area is not (7 or 8))
            {
                foreach (var _ in counsellors)
                {
                    int last=candidates.FindLastIndex(r=>r.Counsellor);
                    if (last<0) break;
                    candidates.RemoveAt(last);
                }
            }
            if (rule.RemoveCaster==1) candidates.Remove(caster);
            if (candidates.Select(r=>r.Position).Distinct().Count()!=candidates.Count)
                throw new NotSupportedException("Lua sort order for tied positions is not established.");
            var sorted=candidates.OrderBy(r=>r.Position).ToArray();
            if (sorted.Length>1 && rule.Special>0) sorted=Filter(sorted,caster,rule,roll);
            if (sorted.Length==1 && rule.Range.Length>0)
                sorted=Expand(sorted[0],team,rule.Range);
            return sorted.Where(r=>rule.Id==101 || rule.Area is 7 or 8 || !r.Counsellor)
                .OrderBy(r=>r.Position).ToArray();
        }

        private static TargetRole[] Filter(TargetRole[] rows,TargetRole caster,TargetRule rule,BattleRoll roll)
        {
            int special=rule.Special!.Value;
            int count=rule.Number??rows.Length;
            double Dx(TargetRole r)=>Math.Abs((double)r.X-caster.X);
            double Dy(TargetRole r)=>Math.Abs((double)r.Y-caster.Y);
            double Distance(TargetRole r)=>special==8 ? Dx(r)+Dy(r)*1000 : Dx(r)*1000+Dy(r);
            TargetRole[] ByDistance(bool far)=>rows.OrderBy(r=>far ? -Distance(r) : Distance(r))
                .ThenBy(r=>r.Position).Take(count).ToArray();
            TargetRole[] ByValue(TargetRole[] targets)
            {
                bool max=special is 2 or 4 or 11 or 13 or 15;
                return targets.OrderBy(r=>max ? -r.Score(special) : r.Score(special))
                    .ThenBy(r=>r.Position).Take(count).ToArray();
            }
            TargetRole[] RandomSubset(TargetRole[] targets)
            {
                if (count>=targets.Length) return targets;
                var pool=targets.ToList();
                var selected=new TargetRole[count];
                for (int i=0;i<count;i++)
                {
                    int index=roll(1,pool.Count,"R_2")-1;
                    if (index<0 || index>=pool.Count) throw new ArgumentOutOfRangeException(nameof(roll));
                    selected[i]=pool[index];
                    pool.RemoveAt(index);
                }
                return selected;
            }
            switch (special)
            {
                case >=1 and <=4: case >=11 and <=16: return ByValue(rows);
                case 5: case 6: case 8: return ByDistance(special==6);
                case 7: return RandomSubset(rows);
                case 9:
                    var x=rows.OrderByDescending(Distance).ThenBy(r=>r.Position).First().X;
                    return rows.Where(r=>r.X==x).OrderBy(Dy).ThenBy(r=>r.Position).Take(1).ToArray();
                case 10:
                    if (rows.Select(r=>r.Y).Distinct().Count()<3) return rows;
                    int skip=roll(2,4,"R_1");
                    if (skip<2 || skip>4) throw new ArgumentOutOfRangeException(nameof(roll));
                    return rows.Where(r=>r.Y!=skip).ToArray();
                case 18: return RandomSubset(ByDistance(true));
                case 17: case 19: case 20: case 21:
                    var column=rows.Where(r=>special==19 ? r.X is 3 or 8 : r.X is 4 or 7).ToArray();
                    if (column.Length==0) column=ByDistance(false);
                    // Lua uses pairs() over a table keyed by grid column. Never guess
                    // the random draw order across two different columns.
                    if (special==21 && count<column.Length && column.Select(r=>r.X).Distinct().Count()>1)
                        throw new NotSupportedException("Unverified multi-column random order.");
                    return special switch {20=>ByValue(column),21=>RandomSubset(column),_=>column};
                default: throw new NotSupportedException("Unknown target filter.");
            }
        }

        private static TargetRole[] Expand(TargetRole center,TargetRole[] team,int[] mask)
        {
            var map=team.Where(r=>r.Enemy==center.Enemy).ToDictionary(r=>r.Position);
            var result=new List<TargetRole>();
            // Lua uses floating division for target_l, even at the edges.
            double top=center.Position/5.0+1;
            int left=center.Position%5+1;
            for (int y=-4;y<=4;y++)
            for (int x=-4;x<=4;x++)
            {
                int index=(y+4)*9+4+(center.Enemy ? -x : x);
                if (mask[index]!=1 || top+y<=0 || top+y>=6 || left+x<=0 || left+x>=6) continue;
                if (map.TryGetValue(center.Position+y*5+x,out var role)) result.Add(role);
            }
            return result.ToArray();
        }
    }
}
