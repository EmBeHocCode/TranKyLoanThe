using System.Security.Cryptography;
using System.Text;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Campaign;

// Internal dispatch data. Never use a client preview or the displayed monster
// team to supply battle stats, random inputs, star rules or opponent waves.
public sealed record DeployedHero(HeroEntry Hero,int Cell,int Position,HeroAttackTemplate? Attacks)
{
    internal static (WaveSkill Common,WaveSkill Angry) SelectAttacks(HeroAttackTemplate template,
        int prototype,bool main,HeroSkillState? state)
    {
        if (template.PrototypeId!=prototype) throw new GameFault(409,"hero_prototype_changed");
        if (state==null) throw new GameFault(409,"hero_skill_state_unverified");
        (int Common,int Angry,int Level) selection;
        try { selection=template.Select(main,state); }
        catch (ArgumentException) { throw new GameFault(409,"invalid_hero_skill_state"); }
        return (new(selection.Common,selection.Level),new(selection.Angry,selection.Level));
    }
}
public sealed record CampaignDeployment(long CharacterId,long Revision,int ChapterId,int StageId,
    string CampaignRevision,string SkillRevision,string DeploymentRevision,int WinCost,int Remaining,
    IReadOnlyList<DeployedHero> Heroes)
{
    // These belong to the revision used to place the fighters. Never serialize
    // these rules into a client DTO or reread different active heads at Bind.
    internal IReadOnlyDictionary<int,SkillDefinition>? Definitions { get; init; }
    internal PveDamageRules? Damage { get; init; }
    public int? EntryCost { get; init; }
    public int? WinRemainder=>WinCost-EntryCost;
    public string? LevelRevision { get; init; }
    public long? AttemptsValidUntil { get; init; }
    public MainHeroProgress? ProjectedVictory { get; init; }

    public long[] MainSlots()
    {
        var slots=new long[6];
        foreach (var member in Heroes) slots[member.Hero.Slot!.Value-1]=member.Hero.Id;
        return slots;
    }

    // Preserve the original fighter order (including enemies) and actor IDs.
    // Only the authorized server combat projection supplies the remaining fields.
    public WaveStart Bind(WaveStart wave,IReadOnlyDictionary<int,long> instances,
        IReadOnlyDictionary<long,HeroSkillState>? states=null)
    {
        var byInstance=Heroes.ToDictionary(h=>h.Hero.Id);
        if (wave.Fighters==null || instances.Count!=Heroes.Count) throw new GameFault(409,"formation_changed");
        if (wave.Seeds==null || wave.Fighters.Length is <2 or >50) throw new GameFault(409,"invalid_wave");
        if (Damage==null || Definitions==null) throw new GameFault(409,"battle_catalog_unverified");
        var fighters=new WaveFighter[wave.Fighters.Length];
        var actors=new HashSet<int>();
        for (int i=0;i<fighters.Length;i++)
        {
            var fighter=wave.Fighters[i];
            if (fighter==null || fighter.Stats==null || fighter.Id<=0 || !actors.Add(fighter.Id))
                throw new GameFault(409,"invalid_wave");
            fighter=fighter with { Stats=new(fighter.Stats) };
            if (fighter.Enemy)
            {
                fighters[i]=fighter;
                continue;
            }
            if (!instances.TryGetValue(fighter.Id,out long id) || !byInstance.Remove(id,out var member))
                throw new GameFault(409,"formation_changed");
            fighters[i]=fighter with {Position=member.Position,Protagonist=member.Hero.IsMain};
            if (member.Attacks is { } attacks)
            {
                var pair=DeployedHero.SelectAttacks(attacks,member.Hero.PrototypeId,member.Hero.IsMain,
                    states?.GetValueOrDefault(id));
                fighters[i]=fighters[i] with {Common=pair.Common,Angry=pair.Angry};
            }
        }
        if (byInstance.Count!=0) throw new GameFault(409,"formation_changed");
        var bound=wave with {Fighters=fighters,Seeds=wave.Seeds.ToArray()};
        DirectWaveReplay.ValidateDispatch(bound,Definitions,Damage);
        return bound;
    }
}

public sealed partial class CampaignService
{
    private static (int Index,CampaignStage Stage,StageRule Rule,int Cost,int MaxStars,int Remaining) Terms(
        CampaignChapter chapter,int stageId,CampaignRules rules,int level,bool requireDispatchTerms)
    {
        int index=Array.FindIndex(chapter.Stages,s=>s.Id==stageId);
        if (index<0 || index>chapter.Passed || chapter.Stages[index].Open!=true)
            throw new GameFault(409,"stage_locked");
        var stage=chapter.Stages[index];
        var rule=rules.Chapters.Single(c=>c.Id==chapter.Id).Stages[index];
        if (rule.RequiredLevel>level) throw new GameFault(409,"stage_level_locked");
        if (requireDispatchTerms && (rule.RequiredLevel==null || rule.EntryCost==null))
            throw new GameFault(409,"stage_terms_unverified");
        if (stage.Quote==null) throw new GameFault(409,"stage_terms_unverified");
        if (rule.WinCost is not int cost || rule.MaxStars is not int max || stage.Remaining is not int left)
            throw new GameFault(409,"stage_terms_unverified");
        if (left<=0) throw new GameFault(409,"no_attempts");
        if (index<chapter.Passed && stage.Stars==null)
            throw new GameFault(409,"previous_stars_unavailable");
        return (index,stage,rule,cost,max,left);
    }

    private (BattlePositionPolicy Gates,FormationSchedule Main,string Revision) Schedules()
    {
        var (gates,main)=placement?.Deployment()??throw new GameFault(409,"arrangement_unverified");
        if (gates==null) throw new GameFault(409,"arrangement_unverified");
        if (main==null) throw new GameFault(409,"formation_policy_unavailable");
        var revision=Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(
            $"{main.Revision}/{gates.Revision}")));
        return (gates,main,revision);
    }

    public CampaignDeployment PrepareDeployment(string account,int stageId)
    {
        if (stageId<1) throw new GameFault(400,"invalid_stage");
        if (stageId==100001) throw new GameFault(409,"tutorial_battle_unverified");
        var (state,profile,roster)=reader.ReadDeployment(account);
        var policy=catalog.Campaign();
        var view=Evaluate(state,policy);
        if (view.Status!="ok") throw new GameFault(409,view.Status);
        var chapter=view.Chapters.SingleOrDefault(c=>c.Stages.Any(s=>s.Id==stageId))
            ?? throw new GameFault(409,"stage_locked");
        var terms=Terms(chapter,stageId,policy!.Value.Rules,state.Level,requireDispatchTerms:true);
        if (terms.Cost>profile.Execution) throw new GameFault(409,"insufficient_execution");
        // Resolve stage access and cost before requiring the display team.
        if (catalog.Opponents(stageId,policy.Value.Revision) is null)
            throw new GameFault(409,"opponents_unverified");
        var (levelRevision,progress)=VictoryProgress(chapter.Kind,terms.Rule,profile.TemplateId,
            profile.Level,profile.Exp,null,preparing:true);
        var battle=catalog.BattleSkills();
        if (battle?.Grid is not { } grid || battle.Value.Damage==null)
            throw new GameFault(409,"battle_grid_unverified");
        var (gates,main,revision)=Schedules();
        var members=new List<DeployedHero>();
        foreach (var hero in roster.Heroes)
        {
            if (hero.Slot is not int slot)
            {
                if (hero.BattlePosition!=null) throw new GameFault(409,"battle_lineup_changed");
                continue;
            }
            if (hero.IsMain!=(slot==1) || slot is <1 or >6) throw new GameFault(409,"formation_changed");
            if (hero.BattlePosition is not int cell || !grid.TryGetValue(cell,out int position))
                throw new GameFault(409,"battle_lineup_changed");
            if (!gates.Levels.TryGetValue(cell,out var level) || profile.Level<level ||
                !main.Slots.Any(s=>s.Slot==slot && profile.Level>=s.MinLevel))
                throw new GameFault(409,"slot_locked");
            var attacks=battle.Value.Heroes?.GetValueOrDefault(hero.TemplateId);
            if (battle.Value.Heroes!=null && attacks==null) throw new GameFault(409,"hero_skills_unverified");
            if (attacks!=null && attacks.PrototypeId!=hero.PrototypeId) throw new GameFault(409,"hero_prototype_changed");
            members.Add(new(hero,cell,position,attacks));
        }
        if (!members.Any(m=>m.Hero.IsMain)) throw new GameFault(409,"starter_required");
        return new(profile.Uid,profile.Revision,chapter.Id,stageId,policy.Value.Revision,battle.Value.Revision,
            revision,terms.Cost,terms.Remaining,members.AsReadOnly())
            {Definitions=battle.Value.Definitions,Damage=battle.Value.Damage,EntryCost=terms.Rule.EntryCost,
                LevelRevision=levelRevision,ProjectedVictory=progress,AttemptsValidUntil=state.DailyUntil};
    }
}
