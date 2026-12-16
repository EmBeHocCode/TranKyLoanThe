using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Campaign;

// Server simulation state at a wave boundary. Not an HTTP input.
public sealed record CampaignEnd(long[] ActiveHeroes,int ActiveEnemies,int AlliedCounsellors,
    int Round,int Limit,bool NewRound,bool HasNextWave,int Condition,int Parameter);

public sealed partial class CampaignService
{
    private sealed record Deployment(int Actor,long Hero,int Cell,int Position,
        [property:JsonIgnore] WaveFighter Fighter,[property:JsonIgnore] HeroSkillState? Skills);

    public VictoryHistory[] History(string account,int stageId) => reader.History(account,stageId);

    // Server battle integration only. No HTTP endpoint accepts a client verdict,
    // replay, stars or pass count. The arena prototype is not a report producer.
    public VictoryReceipt SettleVictory(string account,ResolvedVictory result,CampaignEnd end,ReadOnlySpan<byte> report)
        =>Settle(account,result,end,report,false);

    private static string Digest(ReadOnlySpan<byte> report,ReadOnlySpan<byte> boundary,Guid? battle)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        if (battle.HasValue) hash.AppendData(battle.Value.ToByteArray());
        hash.AppendData(SHA256.HashData(report));
        hash.AppendData(boundary);
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    // Trusted server inputs only. The upstream stage, team and star rules
    // still need verification before this can be used for live gameplay.
    public VictoryReceipt SimulateVictory(string account,ResolvedVictory result,WaveStart start,
        string skillRevision,IReadOnlyDictionary<int,long> instances,IReadOnlyDictionary<long,HeroSkillState>? states=null)
    {
        if (start.Wave!=1 || start.MoreWaves || start.Seeds is not {Length:1} ||
            start.Fighters==null || start.Fighters.Any(f=>f==null) || result.Formation is not {Length:6})
            throw new GameFault(409,"unsupported_wave");
        var allies=start.Fighters.Where(f=>!f.Enemy).Select(f=>f.Id).ToArray();
        if (instances.Count!=allies.Length || allies.Any(k=>!instances.ContainsKey(k)) ||
            instances.Values.Distinct().Count()!=allies.Length ||
            !instances.Values.Order().SequenceEqual(result.Formation.Where(id=>id>0).Order()))
            throw new GameFault(409,"formation_changed");
        var engine=new DirectWaveReplay(catalog);
        var report=engine.ForSettlement(start,skillRevision);
        var actual=engine.Reproduce(report);
        Deployment[]? lineup=null;
        if (actual.Mapped)
        {
            if (result.DeploymentRevision!=null && start.Fighters.Any(f=>!f.Enemy &&
                f.Protagonist!=(instances[f.Id]==result.Formation[0])))
                throw new GameFault(409,"main_hero_mismatch");
            lineup=actual.Positions.Where(f=>!f.Enemy).OrderBy(f=>f.Actor).Select(f=>
                f.Cell is int cell ? new Deployment(f.Actor,instances[f.Actor],cell,f.Position,
                    start.Fighters.Single(actor=>actor.Id==f.Actor),states?.GetValueOrDefault(instances[f.Actor])) :
                    throw new GameFault(409,"battle_position_unmapped")).ToArray();
        }
        if (actual.Result!=FightConclusion.Win) throw new GameFault(409,"battle_lost");
        var survivors=actual.Turns[^1].After.Where(r=>!r.Dead && instances.ContainsKey(r.Id))
            .Select(r=>instances[r.Id]).ToArray();
        var end=new CampaignEnd(survivors,0,0,actual.Round,start.Limit,false,false,0,0);
        return Settle(account,result,end,report,true,skillRevision,lineup);
    }

    public CampaignReplay Replay(string account,Guid battle)
    {
        var saved=reader.Replay(account,battle);
        if (Digest(saved.Recording,saved.Boundary,battle)!=saved.Digest)
            throw new GameFault(409,"replay_invalid");
        try
        {
            var replay=new DirectWaveReplay(catalog).Reproduce(saved.Recording);
            if (replay.Result!=FightConclusion.Win) throw new GameFault(409,"replay_invalid");
            return new CampaignReplay(battle,saved.Stage,replay.Round,replay.Turns,replay.Positions);
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or JsonException or NotSupportedException)
        { throw new GameFault(409,"replay_unverified"); }
    }

    private (string? Revision,MainHeroProgress? Progress) VictoryProgress(int kind,StageRule rule,
        int template,int level,long exp,string? revision,bool preparing)
    {
        if (rule.NormalPlayerReward is not int reward || reward<0)
            throw new GameFault(409,"player_reward_unverified");
        if (reward==0) return (null,null);
        if (kind!=1) throw new GameFault(409,"elite_exp_unverified");
        var levels=catalog.Levels();
        if (levels==null || !preparing && levels.Revision!=revision)
            throw new GameFault(409,"level_catalog_changed");
        return (levels.Revision,HeroProgression.CampaignExp(levels.Rules,template,level,exp,reward));
    }

    private VictoryReceipt Settle(string account,ResolvedVictory result,CampaignEnd end,ReadOnlySpan<byte> report,bool archive,
        string? skillRevision=null,Deployment[]? lineup=null)
    {
        if (report.IsEmpty || result.CharacterId<1 || result.StageId<1 || result.ChapterId<1 ||
            result.ConfigRevision?.Length!=64 || result.Formation is not {Length:6} ||
            result.Formation[0]<=0 || result.Formation.Any(id=>id<0))
            throw new GameFault(400,"invalid_battle_result");
        if (result.StageId==100001) throw new GameFault(409,"tutorial_battle_unverified");
        var policy=catalog.Campaign();
        if (end.ActiveHeroes==null || end.ActiveHeroes.Any(id=>id<=0 || !result.Formation.Contains(id)) ||
            end.ActiveHeroes.Distinct().Count()!=end.ActiveHeroes.Length)
            throw new GameFault(409,"invalid_active_roles");
        if (end.Condition==4) throw new GameFault(409,"hp_condition_unverified");
        int verdict;
        try
        {
            verdict=FightConclusion.Evaluate(end.ActiveHeroes.Length,end.ActiveEnemies,end.AlliedCounsellors,
                end.Round,end.Limit,end.NewRound,end.HasNextWave,end.Condition,end.Parameter,false,0);
        }
        catch (ArgumentOutOfRangeException) { throw new GameFault(409,"invalid_wave"); }
        if (verdict!=FightConclusion.Win)
            throw new GameFault(409,verdict==FightConclusion.Loss ? "battle_lost" : "battle_not_finished");
        // Keep the original bytes of pre-grid receipts. For mapped battles the
        // digest also binds actor IDs to their actual owned instances and cells.
        var boundary=lineup==null ? JsonSerializer.SerializeToUtf8Bytes(end) :
            JsonSerializer.SerializeToUtf8Bytes(new {end,lineup});
        string digest=Digest(report,boundary,archive ? result.BattleId : null);
        return inventory.SettleVictory(account,result,digest,(state,template,exp,saved)=>
        {
            var current=catalog.BattleSkills();
            if (archive && current?.Revision!=skillRevision) throw new GameFault(409,"battle_catalog_changed");
            if (lineup==null)
            {
                if (result.DeploymentRevision!=null || saved.Count!=0 || current?.Grid!=null || current?.Heroes!=null ||
                    placement?.BattlePositions()!=null)
                    throw new GameFault(409,"battle_grid_unverified");
            }
            else
            {
                if (saved.Count!=lineup.Length || lineup.Any(p=>!saved.TryGetValue(p.Cell,out var hero) || hero.Hero!=p.Hero))
                    throw new GameFault(409,"battle_lineup_changed");
                if (current?.Heroes is { } templates)
                {
                    foreach (var member in lineup)
                    {
                        var owned=saved[member.Cell];
                        if (!templates.TryGetValue(owned.Template,out var attacks))
                            throw new GameFault(409,"hero_skills_unverified");
                        var pair=DeployedHero.SelectAttacks(attacks,owned.Prototype,owned.Hero==result.Formation[0],member.Skills);
                        if (pair.Common!=member.Fighter.Common || pair.Angry!=member.Fighter.Angry)
                            throw new GameFault(409,"hero_skills_changed");
                    }
                }
                var (gates,main,revision)=Schedules();
                if (lineup.Any(p=>!gates.Levels.TryGetValue(p.Cell,out var min) || state.Level<min) ||
                    result.Formation.Where((id,i)=>id!=0 && !main.Slots.Any(s=>s.Slot==i+1 && s.MinLevel<=state.Level)).Any())
                    throw new GameFault(409,"slot_locked");
                if (result.DeploymentRevision!=revision) throw new GameFault(409,"deployment_catalog_changed");
            }
            var view=Evaluate(state,policy);
            if (view.Status!="ok") throw new GameFault(409,view.Status);
            if (view.ConfigRevision!=result.ConfigRevision) throw new GameFault(409,"catalog_changed");
            var chapter=view.Chapters.SingleOrDefault(c=>c.Id==result.ChapterId)
                ?? throw new GameFault(409,"unknown_chapter");
            var (index,stage,rule,cost,max,left)=Terms(chapter,result.StageId,policy!.Value.Rules,state.Level,
                requireDispatchTerms:archive || result.DeploymentRevision!=null);
            if (chapter.Kind==1 ? result.Stars is <1 or >3 || result.EliteBits!=0 :
                result.Stars!=0 || result.EliteBits is <1 or >7)
                throw new GameFault(409,"invalid_star_result");
            var best=ChapterStars.Merge(stage.Stars??0,stage.EliteBits??0,result.Stars,result.EliteBits);
            if (best.Stars>max) throw new GameFault(409,"invalid_star_result");
            // CopyProxy increments the normal counter only. Elite bits alone
            // cannot unlock a stage. Require an independent server frontier.
            int passed=Math.Max(chapter.Passed,index+1);
            if (chapter.Kind==2 && result.ConfirmedElitePassed!=passed)
                throw new GameFault(409,"elite_progress_unverified");
            if (chapter.Kind==1 && result.ConfirmedElitePassed!=null)
                throw new GameFault(409,"invalid_battle_result");
            var (_,progress)=VictoryProgress(chapter.Kind,rule,template,state.Level,exp,result.LevelRevision,preparing:false);
            return new VictoryUpdate(passed,best.Stars,best.Bits,cost,left-1,progress);
        },archive ? (report.ToArray(),boundary) : null);
    }
}
