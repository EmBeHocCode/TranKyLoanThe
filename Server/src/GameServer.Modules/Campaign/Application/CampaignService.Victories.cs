using System.Security.Cryptography;
using System.Text.Json;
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
    public VictoryHistory[] History(string account,int stageId) => reader.History(account,stageId);

    // Server battle integration only. No HTTP endpoint accepts a client verdict,
    // replay, stars or pass count. The arena prototype is not a report producer.
    public VictoryReceipt SettleVictory(string account,ResolvedVictory result,CampaignEnd end,ReadOnlySpan<byte> report)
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
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(SHA256.HashData(report));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(end));
        string digest=Convert.ToHexStringLower(hash.GetHashAndReset());
        var levels=result.LevelRevision==null ? null : catalog.Levels();
        return inventory.SettleVictory(account,result,digest,(state,template,exp)=>
        {
            var view=Evaluate(state,policy);
            if (view.Status!="ok") throw new GameFault(409,view.Status);
            if (view.ConfigRevision!=result.ConfigRevision) throw new GameFault(409,"catalog_changed");
            var chapter=view.Chapters.SingleOrDefault(c=>c.Id==result.ChapterId)
                ?? throw new GameFault(409,"unknown_chapter");
            int index=Array.FindIndex(chapter.Stages,s=>s.Id==result.StageId);
            if (index<0 || index>chapter.Passed || chapter.Stages[index].Open!=true)
                throw new GameFault(409,"stage_locked");
            var stage=chapter.Stages[index];
            var rule=policy!.Value.Rules.Chapters.Single(c=>c.Id==chapter.Id).Stages[index];
            if (rule.WinCost is not int cost || rule.MaxStars is not int max || stage.Remaining is not int left)
                throw new GameFault(409,"stage_terms_unverified");
            if (left<=0) throw new GameFault(409,"no_attempts");
            if (index<chapter.Passed && stage.Stars==null)
                throw new GameFault(409,"previous_stars_unavailable");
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
            if (rule.NormalPlayerReward is not int reward || reward<0)
                throw new GameFault(409,"player_reward_unverified");
            MainHeroProgress? progress=null;
            if (reward>0)
            {
                if (chapter.Kind!=1) throw new GameFault(409,"elite_exp_unverified");
                if (levels==null || levels.Revision!=result.LevelRevision)
                    throw new GameFault(409,"level_catalog_changed");
                progress=HeroProgression.CampaignExp(levels.Rules,template,state.Level,exp,reward);
            }
            return new VictoryUpdate(passed,best.Stars,best.Bits,cost,left-1,progress);
        });
    }
}
