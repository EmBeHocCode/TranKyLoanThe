using System;
using System.Collections.Generic;
using System.Linq;

namespace TranKyLoanThe.GameServer.Battle
{
    // Only state deltas after a successful run. Application order, duration and
    // immunity resolution belong to the buff manager, not to the hit formula.
    public sealed class CombatRestrictions
    {
        private sealed class Entry
        {
            public int Common,Angry,Trigger,Force,Runs;
            public bool Dodge;
            public int? Charges;
        }

        private readonly SortedDictionary<int,Entry> active=new SortedDictionary<int,Entry>();
        internal readonly SortedDictionary<int,BuffTiming> Timings=new SortedDictionary<int,BuffTiming>();
        private int lastKey;
        public long Common { get; private set; }
        public long Angry { get; private set; }
        public long Trigger { get; private set; }
        public long ForceDodge { get; private set; }
        public int ActiveCount=>active.Count;
        internal bool Contains(int key)=>active.ContainsKey(key);
        internal bool IsNew(int key)=>key>lastKey;

        public void Apply(int key,int common,int angry,int trigger,int force)
            =>Add(key,common,angry,trigger,force,false,null);

        // Only for effect_state 163 with a confirmed BuffForceDodge handler.
        // Null means an explicitly unlimited effect, never an unreadable expression.
        public void ApplyForceDodge(int key,int? charges,int configuredState)
            =>Add(key,0,0,0,configuredState,true,charges);

        private void Add(int key,int common,int angry,int trigger,int force,bool dodge,int? charges)
        {
            if (!IsNew(key) || charges<0 || common<0 || angry<0 || trigger<0 || force<0)
                throw new ArgumentOutOfRangeException(nameof(key),"Invalid state projection.");
            var entry=new Entry{Common=common,Angry=angry,Trigger=trigger,Force=force,
                Dodge=dodge,Charges=charges,Runs=1};
            active.Add(key,entry);
            lastKey=key;
            Common+=common;
            Angry+=angry;
            Trigger+=trigger;
            ForceDodge+=force+(dodge ? 1L : 0L);
        }

        public void Repeat(int key)
        {
            var entry=active[key];
            entry.Runs=checked(entry.Runs+1);
            if (entry.Dodge) ForceDodge++;
        }

        public bool Remove(int key)
        {
            if (!active.TryGetValue(key,out var entry)) return false;
            active.Remove(key);
            Timings.Remove(key);
            Common-=entry.Common;
            Angry-=entry.Angry;
            Trigger-=entry.Trigger;
            ForceDodge-=entry.Force+(entry.Dodge ? (long)entry.Runs : 0L);
            return true;
        }

        public bool Allows(SkillSetup skills,PreparedSkill skill)
        {
            if (skill==skills.Angry) return Angry<=0;
            if (skill==skills.Common) return Common<=0;
            if (skill.Type!=3 || Trigger<=0) return true;
            return skill.Trigger?.OpposeDebuff switch {
                1=>true,0=>false,_=>throw new NotSupportedException("Missing debuff override evidence.")
            };
        }

        public bool ConsumeForceDodge()
        {
            if (ForceDodge<=0) return false;
            var first=active.FirstOrDefault(pair=>pair.Value.Dodge);
            if (first.Value?.Charges is int charges)
            {
                first.Value.Charges=charges-1;
                if (charges<=1) Remove(first.Key);
            }
            return true;
        }

        public bool Hit(LuaBattleMath.Attribute attacker,LuaBattleMath.Attribute defender,
            LuaBattleMath.Attribute skill,bool skipDodge,RollRule rule,LuaBattleMath.BattleRoll roll)
            =>LuaBattleMath.Hit(attacker,defender,skill,skipDodge,rule,roll,ConsumeForceDodge);
    }
}
