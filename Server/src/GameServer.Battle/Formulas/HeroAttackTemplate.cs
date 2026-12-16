using System;

namespace TranKyLoanThe.GameServer.Battle
{
    // A numeric template and explicit server-side state. Never execute config.
    public sealed class HeroAttackTemplate
    {
        public int TemplateId { get; set; }
        public int PrototypeId { get; set; }
        public int Common { get; set; }
        public int Angry { get; set; }
        public int? AwakeCommon { get; set; }
        public int? AwakeAngry { get; set; }

        // HeroInfo.getCommonSkill / getAngrySkill. A joint skill may replace
        // the protagonist's star soul skill, except at dark gold maximum.
        public (int Common,int Angry,int Level) Select(bool protagonist,HeroSkillState state)
        {
            if (state==null) throw new ArgumentNullException(nameof(state));
            if (Common<=0 || Angry<=0 || AwakeCommon<=0 || AwakeAngry<=0 ||
                state.ReplaceCommon<=0 || state.ReplaceAngry<=0 || state.StarSoul<=0 || state.Joint<=0)
                throw new ArgumentException("Invalid attack ID.");
            bool awake=state.AwakeChange && !state.DarkGoldMax && !state.GoldMax;
            int common=state.ReplaceCommon ?? (awake ? AwakeCommon : null) ?? Common;
            int angry=state.ReplaceAngry ?? (awake ? AwakeAngry : null) ?? Angry;
            if (protagonist) angry=state.StarSoul ?? angry;
            if (!state.DarkGoldMax) angry=state.Joint ?? angry;
            return (common,angry,1);
        }
    }

    public sealed class HeroSkillState
    {
        public bool AwakeChange { get; }
        public bool GoldMax { get; }
        public bool DarkGoldMax { get; }
        public int? ReplaceCommon { get; }
        public int? ReplaceAngry { get; }
        public int? StarSoul { get; }
        public int? Joint { get; }

        public HeroSkillState(bool awakeChange,bool goldMax,bool darkGoldMax,
            int? replaceCommon,int? replaceAngry,int? starSoul,int? joint)
        {
            AwakeChange=awakeChange;
            GoldMax=goldMax;
            DarkGoldMax=darkGoldMax;
            ReplaceCommon=replaceCommon;
            ReplaceAngry=replaceAngry;
            StarSoul=starSoul;
            Joint=joint;
        }
    }
}
