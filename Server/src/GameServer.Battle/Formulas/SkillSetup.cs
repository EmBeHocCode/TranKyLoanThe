using System;
using System.Collections.Generic;
using System.Linq;

namespace TranKyLoanThe.GameServer.Battle
{
    // Numeric projection only. No expressions, executable config or client verdicts.
    public sealed class SkillDefinition
    {
        public int Id { get; set; }
        public int Type { get; set; }
        public int? ExecuteCount { get; set; }
        public int? RageCost { get; set; }
        public int? Channel { get; set; }
        public TargetRule? Target { get; set; }
        public DirectAttack? Attack { get; set; }
        public NumericTrigger? Trigger { get; set; }
        public int[] Phases { get; set; } = null!;
        public int[] Children { get; set; } = null!;
        public int[] Before { get; set; } = null!;
        public int[] After { get; set; } = null!;
        public double[][] Initial { get; set; } = null!;
        public double[][] Growth { get; set; } = null!;

        public void Validate()
        {
            Trigger?.Validate(Type);
            if (Target!=null && Type is not (1 or 2)) throw new ArgumentException("Expected a direct attack.");
            Target?.Validate();
            Attack?.Validate();
            if (Attack!=null && (Type is not (1 or 2) || Channel is not (>=1 and <=6)))
                throw new ArgumentException("Unsupported direct attack channel.");
            if (Type==1 && RageCost.HasValue!=Channel.HasValue || RageCost<0 || Channel<0 ||
                Type!=1 && (RageCost.HasValue || Channel.HasValue && Attack==null))
                throw new ArgumentException("Incomplete or invalid rage rule.");
            bool Invalid(double[][] pairs) => pairs==null || pairs.Any(p=>p==null || p.Length!=2 ||
                p[0]<1 || p[0]>30 || p[0]!=Math.Truncate(p[0]) || !double.IsFinite(p[1]));
            if (Id<=0 || Type is not (1 or 2 or 3 or 5) || ExecuteCount<0 ||
                Phases==null || Phases.Any(p=>p<0) || Phases.Length>0 && Phases.Sum(p=>(long)p)!=10000 ||
                Children==null || Before==null || After==null ||
                Children.Concat(Before).Concat(After).Any(id=>id<=0) || Invalid(Initial) || Invalid(Growth))
                throw new ArgumentException("Invalid or unsupported skill projection.");
        }
    }

    public sealed class SkillInput
    {
        public int Id { get; set; }
        public int Level { get; set; } = 1;
        public (int Id,int Level)[] Children { get; set; } = Array.Empty<(int,int)>();
        public (int Id,int Level)[] Before { get; set; } = Array.Empty<(int,int)>();
        public (int Id,int Level)[] After { get; set; } = Array.Empty<(int,int)>();
        public IReadOnlyDictionary<int,double>? Joint { get; set; }
        public IReadOnlyDictionary<int,double>? Damage { get; set; }
    }

    public sealed class PreparedSkill
    {
        public int Id { get; }
        public int Type { get; }
        public int Level { get; }
        public int ExecuteCount { get; }
        public int? RageCost { get; }
        public int? Channel { get; }
        public TargetRule? Target { get; }
        public DirectAttack? Attack { get; }
        private readonly int[] phases;
        public TriggerState? Trigger { get; }
        public double[] Attributes { get; } = new double[31]; // Lua indices 1..30
        public (int Id,int Level)[] Before { get; }
        public (int Id,int Level)[] After { get; }

        internal PreparedSkill(SkillDefinition definition,SkillInput input,bool child)
        {
            definition.Validate();
            Id=definition.Id;
            Type=definition.Type;
            Level=input.Level;
            if (Level<1 || input.Id!=Id) throw new ArgumentException("Invalid skill identity or level.");
            ExecuteCount=definition.ExecuteCount??9999;
            RageCost=definition.RageCost;
            Channel=definition.Channel;
            Target=definition.Target?.Copy();
            Attack=definition.Attack?.Copy();
            phases=(int[])definition.Phases.Clone();
            if (definition.Trigger!=null) Trigger=new TriggerState(definition.Trigger,ExecuteCount);
            foreach (var pair in definition.Initial) Attributes[(int)pair[0]]=pair[1];
            foreach (var pair in definition.Growth) Attributes[(int)pair[0]]+=pair[1]*(Level-1);
            void Apply(IReadOnlyDictionary<int,double>? adjustments)
            {
                if (adjustments==null) return;
                foreach (var pair in adjustments)
                {
                    if (pair.Key<1 || pair.Key>30) throw new ArgumentException("Invalid skill attribute.");
                    Attributes[pair.Key]+=pair.Value;
                }
            }
            Apply(input.Joint);
            Apply(input.Damage);
            if (Attributes.Any(v=>!double.IsFinite(v))) throw new ArgumentException("Nonfinite attribute.");
            int buffLevel=!child && definition.Type is 1 or 2 ? 1 : Level;
            Before=definition.Before.Select(id=>(id,buffLevel)).Concat(input.Before).ToArray();
            After=definition.After.Select(id=>(id,buffLevel)).Concat(input.After).ToArray();
            if (Before.Concat(After).Any(p=>p.Id<=0 || p.Level<=0))
                throw new ArgumentException("Invalid buffer identity or level.");
        }

        // FightUtils.damageCalculate splits presentation only. Never feed
        // these packets back into server HP, limits, shields or counters.
        public double[] PresentationDeltas(double total,bool simple)
        {
            if (!double.IsFinite(total)) throw new ArgumentOutOfRangeException(nameof(total));
            if (simple || phases.Length==0) return new[]{total};
            var result=new double[phases.Length];
            double left=total;
            for (int i=0;i<phases.Length-1;i++)
            {
                result[i]=Math.Truncate(phases[i]/10000d*total);
                left-=result[i];
            }
            result[result.Length-1]=left;
            return result;
        }
    }

    // BaseUnit.initSkill routes roots in input order. SkillFactory expands only direct children.
    public sealed class SkillSetup
    {
        public PreparedSkill? Angry { get; }
        public PreparedSkill? Common { get; }
        public IReadOnlyList<PreparedSkill> Ordered { get; }
        public IReadOnlyList<PreparedSkill> Triggers { get; }
        public IReadOnlyList<PreparedSkill> Passives { get; }

        public SkillSetup(IReadOnlyDictionary<int,SkillDefinition> definitions,IEnumerable<SkillInput> inputs)
        {
            var all=new List<PreparedSkill>();
            var triggers=new List<PreparedSkill>();
            var passives=new List<PreparedSkill>();
            SkillDefinition Resolve(int id) => definitions.TryGetValue(id,out var d) ? d :
                throw new ArgumentException("Skill is absent from the active catalog.");
            foreach (var input in inputs)
            {
                var rule=Resolve(input.Id);
                var skill=new PreparedSkill(rule,input,false);
                all.Add(skill);
                foreach (var (id,level) in rule.Children.Select(id=>(id,1)).Concat(input.Children))
                    all.Add(new PreparedSkill(Resolve(id),new SkillInput { Id=id,Level=level },true));
                switch (rule.Type)
                {
                    case 1: Angry=skill; break;
                    case 2: Common=skill; break;
                    case 3: triggers.Add(skill); break;
                    case 5: passives.Add(skill); break;
                }
            }
            Ordered=all.AsReadOnly();
            Triggers=triggers.AsReadOnly();
            Passives=passives.AsReadOnly();
        }
    }
}
