using System;
using System.Linq;
using static TranKyLoanThe.GameServer.Battle.LuaBattleMath;

namespace TranKyLoanThe.GameServer.Battle
{
    // Numeric projection of fightBaseData.battle_config row 1. No implicit tuning defaults.
    public sealed class PveDamageRules
    {
        public double[] Critical { get; set; }=null!;
        public double[] Parry { get; set; }=null!;
        public double[] Hit { get; set; }=null!;
        public double[] Physical { get; set; }=null!;
        public double[] Spell { get; set; }=null!;
        public double[] CommonTeam { get; set; }=null!;
        public double[] RageTeam { get; set; }=null!;
        public int FloatingDamage { get; set; }=-1;
        public double ShatterDefense { get; set; }=double.NaN;
        public double EnvironmentLimit { get; set; }=double.NaN;
        public double DodgeReduction { get; set; }=double.NaN;

        internal PveDamageRules Snapshot()
        {
            Validate();
            var copy=(PveDamageRules)MemberwiseClone();
            copy.Critical=Critical.ToArray();
            copy.Hit=Hit.ToArray();
            copy.Parry=Parry.ToArray();
            copy.Physical=Physical.ToArray();
            copy.Spell=Spell.ToArray();
            copy.CommonTeam=CommonTeam.ToArray();
            copy.RageTeam=RageTeam.ToArray();
            return copy;
        }

        public void Validate()
        {
            static bool Valid(double[]? a,int count)=>a!=null && a.Length==count && a.All(double.IsFinite);
            static bool Rates(double[] a,int length)=>Valid(a,length) && a[0]>0 && a[1]>0 && a[2]<=a[3] &&
                (length==4 || a[4]>=0 && a[5]>=0);
            if (!Rates(Critical,6) || !Rates(Parry,4) || !Rates(Hit,6) || !Valid(Physical,2) || !Valid(Spell,2) ||
                !double.IsFinite(ShatterDefense) || !double.IsFinite(EnvironmentLimit) || EnvironmentLimit<0 ||
                !double.IsFinite(DodgeReduction) || FloatingDamage<0 ||
                CommonTeam is not {Length:>0} || RageTeam is not {Length:>0} ||
                !CommonTeam.All(double.IsFinite) || !RageTeam.All(double.IsFinite))
                throw new ArgumentException("Missing or invalid numeric PvE damage configuration.");
        }
    }

    public sealed class DirectAttack
    {
        public int DamageType { get; set; }=-1;
        public int SkipDodge { get; set; }=-1;
        public int SkipCrit { get; set; }=-1;
        public int SkipParry { get; set; }=-1;
        public int Special { get; set; }=-1;
        public int ReplaceBase { get; set; }=-1;
        internal DirectAttack Copy()=>(DirectAttack)MemberwiseClone();
        internal void Validate()
        {
            if (DamageType<0 || SkipDodge is not (0 or 1) || SkipCrit is not (0 or 1) ||
                SkipParry is not (0 or 1) || Special is not (0 or 1) || ReplaceBase is not (0 or 1))
                throw new ArgumentException("Invalid direct attack projection.");
        }
    }

    // Attributes supplied before per-pair modifiers. This calculator neither
    // infers a fighter's level nor assigns equipment from the display roster.
    public sealed class AttackUnit
    {
        public LuaBattleMath.Attribute Attr { get; }
        public int Country { get; }
        public bool Reserve { get; }
        public double SkillRate { get; }
        public double TeamDamage { get; }
        public double LastDamage { get; }
        public bool Protagonist { get; }
        public int AbilityType { get; }
        public double AbilityDamage { get; }
        public double AbilityDefense { get; }

        internal AttackUnit WithLastDamage(double last)=>new AttackUnit(Attr,Country,Protagonist,Reserve,
            SkillRate,TeamDamage,last,AbilityType,AbilityDamage,AbilityDefense);

        // FightOperateLogic.addDamageFinalAttr applies to this pair only.
        internal AttackUnit Against(AttackUnit opponent,bool attacking)
        {
            if (AbilityType==0 || Attr(6+AbilityType)<=opponent.Attr(6+AbilityType)) return this;
            int key=attacking ? 51 : 52;
            double bonus=attacking ? AbilityDamage : AbilityDefense;
            return new AttackUnit(i=>Attr(i)+(i==key ? bonus : 0),Country,Protagonist,Reserve,
                SkillRate,TeamDamage,LastDamage);
        }

        public AttackUnit(LuaBattleMath.Attribute attr,int country,bool protagonist,bool reserve,
            double skillRate,double teamDamage,double lastDamage,int abilityType=0,double abilityDamage=0,double abilityDefense=0)
        {
            if (abilityType is <0 or >2 || !double.IsFinite(abilityDamage) || !double.IsFinite(abilityDefense))
                throw new ArgumentException("Invalid ability projection.");
            AbilityType=abilityType;
            AbilityDamage=abilityDamage;
            AbilityDefense=abilityDefense;
            Protagonist=protagonist;
            if (country<0 || !double.IsFinite(skillRate) || !double.IsFinite(teamDamage) || !double.IsFinite(lastDamage))
                throw new ArgumentException("Invalid attack snapshot.");
            Attr=attr??throw new ArgumentNullException(nameof(attr));
            Country=protagonist ? 0 : country;
            Reserve=reserve;
            SkillRate=skillRate;
            TeamDamage=teamDamage;
            LastDamage=lastDamage;
        }
    }

    public readonly struct AttackReaction
    {
        public bool Critical { get; }
        public bool Parry { get; }
        public bool Hit { get; }
        public double Damage { get; }
        public double Cure { get; }
        public double ActorPower { get; }
        public double TargetPower { get; }
        public double KillPower { get; }
        public double Vampirism { get; }
        public int Flags=>(Critical ? 4 : 0)+(Parry ? 2 : 0)+(Hit ? 1 : 0);
        internal AttackReaction(bool critical,bool parry,bool hit,double damage,double cure,
            double actorPower,double targetPower,double killPower,double vampirism)
        {
            Critical=critical;
            Parry=parry;
            Hit=hit;
            Damage=Math.Floor(damage);
            Cure=Math.Floor(cure);
            ActorPower=actorPower;
            TargetPower=targetPower;
            KillPower=killPower;
            Vampirism=Math.Floor(vampirism);
        }
    }

    public static class PveAttack
    {
        private static RollRule Rate(double[] a)=>new RollRule(a[0],a[1],a[2],a[3],
            a.Length==6 ? a[4] : 0,a.Length==6 ? a[5] : 0);
        private static double Bound(double value,double lo,double hi)=>Math.Max(lo,Math.Min(value,hi));

        public static AttackReaction Determine(AttackUnit actor,AttackUnit target,PreparedSkill skill,
            PveDamageRules config,int count,BattleRandom random,CombatRestrictions defender)
        {
            config.Validate();
            var rule=skill.Attack??throw new NotSupportedException("Missing numeric attack rule.");
            int channel=skill.Channel!.Value;
            var team=skill.Type==1 ? config.RageTeam : config.CommonTeam;
            if (count<1 || (channel is 1 or 2 && actor.TeamDamage>0 && count>team.Length))
                throw new ArgumentOutOfRangeException(nameof(count));
            if (channel==4) return new AttackReaction(false,false,true,0,1,0,0,0,0);
            if (channel is 1 or 2)
                (actor,target)=(actor.Against(target,true),target.Against(actor,false));
            var a=actor.Attr;
            var t=target.Attr;
            double S(int i)=>skill.Attributes[i];
            bool crit=Critical(a,t,S,rule.SkipCrit==1,Rate(config.Critical),random.Next);
            bool parry=Parry(a,t,S,rule.SkipParry==1,Rate(config.Parry),random.Next);
            bool hit=defender.Hit(a,t,S,rule.SkipDodge==1,Rate(config.Hit),random.Next);
            double damage=0,cure=0;
            if (hit && channel==3) cure=SkillHeal(BaseValue(a,S),a,t);
            if ((hit && channel is 1 or 2) || channel==6)
            {
                damage=Damage(actor,target,skill,config,crit,parry,team,count,random);
                if (!hit) damage=damage*config.DodgeReduction/Scale;
            }
            double vamp=hit && S(21)>0 && damage>0 ? damage*S(21)/Scale : 0;
            return new AttackReaction(crit,parry,hit,damage,cure,AttackerPower(a,S),TargetPower(t,S),
                hit ? KillPower(a,S) : 0,vamp);
        }

        private static double Stat(LuaBattleMath.Attribute a,int i)=>a(i)*(1+a(i+10)/Scale);
        private static double BaseValue(LuaBattleMath.Attribute a,LuaBattleMath.Attribute s)
        {
            double common=Stat(a,9)+a(109);
            return s(1)+s(2)/Scale*(Stat(a,2)+common)+s(3)/Scale*(Stat(a,3)+common)
                +s(5)/Scale*(Stat(a,4)+a(114))+s(6)/Scale*(Stat(a,5)+a(115));
        }

        private static readonly int[] Anti={154,59,60,61,62,149},Counter={155,63,64,65,66,150},
            IgnoreAnti={158,160,161,162,163,168},IgnoreCounter={159,164,165,166,167,169};

        private static double Country(AttackUnit actor,AttackUnit target)
        {
            int ac=actor.Country,tc=target.Country;
            var a=actor.Attr;
            var t=target.Attr;
            double anti=tc<6 ? a(Anti[tc])/Scale : 0;
            double counter=ac<6 ? t(Counter[ac])/Scale : 0;
            double ia=ac<6 ? Math.Min(t(IgnoreAnti[ac])/Scale,anti) : 0;
            double ic=tc<6 ? Math.Min(a(IgnoreCounter[tc])/Scale,counter) : 0;
            return (1+anti-counter+ic-ia)*Bound(1+a(176)/Scale-t(177)/Scale,0.4,2.5);
        }

        private static double Damage(AttackUnit actor,AttackUnit target,PreparedSkill skill,PveDamageRules c,
            bool crit,bool parry,double[] team,int count,BattleRandom random)
        {
            var a=actor.Attr;
            var t=target.Attr;
            var attack=skill.Attack!;
            double S(int i)=>skill.Attributes[i];
            bool rage=skill.Type==1,mental=skill.Channel==6;
            if (mental && a(109)<=0) return 0;
            double env=Math.Max(0,1+Bound(a(100)-t(101),-c.EnvironmentLimit,c.EnvironmentLimit)/Scale+
                (a(51)-t(52))/Scale);
            double critical=crit ? Math.Max(1,1+a(42)/Scale-t(175)/Scale) : 1;
            double block=parry ? Math.Max(0.25,1-t(40)/Scale) : 1;
            double system=Math.Max(1+(a(53)-t(54))/Scale,0);
            double raw,min=0;
            bool useMinimum=false;
            if (mental) raw=a(109)*S(22)/Scale*env*critical*block*system;
            else
            {
                double common=Stat(a,9)+a(109), defense=t(87)*(1+t(88)/Scale);
                double Term(int attr,int flat,int rate,int extra)=>
                    (Stat(a,attr)+common-(Stat(t,attr+2)+t(extra)+defense-S(flat)-a(214))*
                        Bound(1-S(rate)/Scale-a(215)/Scale,0,3));
                double rate=actor.SkillRate;
                double value=Math.Floor(S(1)+S(2)/Scale*rate/Scale*Term(2,17,19,114)+
                    S(3)/Scale*rate/Scale*Term(3,18,20,115)+S(5)/Scale*rate/Scale*(Stat(a,4)+a(114))+
                    S(6)/Scale*rate/Scale*(Stat(a,5)+a(115)));
                min=BaseValue(a,S)*(c.ShatterDefense/Scale)*(crit ? 1.5 : 1)*(parry ? 0.5 : 1);
                if (attack.ReplaceBase==1 && actor.LastDamage>0) value=min=actor.LastDamage;
                value=Math.Floor(value);
                min=Math.Floor(min);
                useMinimum=value<=0 && attack.ReplaceBase==0;
                double main=skill.Channel==1 ? PhysicalDamage(value,a,t,c.Physical[0],c.Physical[1])
                    : SpellDamage(value,a,t,c.Spell[0],c.Spell[1]);
                double factor=env*Math.Max(1+(a(rage ? 138 : 140)-t(rage ? 139 : 141))/Scale+
                    (a(47)-t(48))/Scale,0)*critical*block*system*Country(actor,target);
                factor*=1+random.Next(-c.FloatingDamage,c.FloatingDamage,"R_6")/(double)Scale;
                raw=attack.ReplaceBase==1 ? value : main*factor+a(32)-t(33);
            }
            double absolute=Bound(1+a(151)/Scale-t(152)/Scale,0.1,2);
            double injury=Bound(1+a(170)/Scale-t(171)/Scale,0.5,2);
            double super=(1+Bound(a(178)/Scale,0,1.5))*(1-Bound(t(179)/Scale,0,0.8));
            int type=attack.DamageType;
            int add=type switch { >=1 and <=4=>184,101=>196,102=>198,_=>0 };
            double typeFactor=add==0 ? 1 : 1+a(add)/Scale-t(add+1)/Scale;
            if (type is >=2 and <=4) typeFactor=typeFactor+a(182+type*2)/Scale-t(183+type*2)/Scale;
            double direct=Bound(1+a(rage ? 201 : 200)/Scale,0.1,20);
            double resistance=type is 102 or 103 ? 1/(1+Bound(t(type==102 ? 207 : 206)/Scale,0,5)) : 1;
            double pierce=a(208)/Scale,guard=t(209)/Scale;
            double penetration=Bound(pierce>guard ? 1+pierce-guard : 1/(1-pierce+guard),0,5);
            double reserve=actor.Reserve ? 1 : Bound(1-t(213)/Scale,0.01,5);
            raw=raw*absolute*injury*super*Math.Max(typeFactor,0)*direct*resistance*penetration*reserve;
            if (mental) return Math.Max(0,raw);
            min=min*absolute*injury*super*direct*resistance*penetration*reserve;
            double extra=actor.TeamDamage>0 ? actor.TeamDamage*team[count-1]/Scale : 0;
            return Math.Floor(useMinimum ? min : Math.Max(raw,min))+Math.Floor(extra*Bound(1+a(212)/Scale,0.0001,2));
        }
    }
}
