using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using System.Security.Cryptography;
using System.Text;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using TranKyLoanThe.GameServer.Modules.Hero;

namespace TranKyLoanThe.GameServer.Modules.Campaign;

public sealed partial class CampaignService(SqliteCampaignReader reader, AssetCatalog catalog,
    SqliteAssetRepository inventory, ConfigCatalog unlocks, FormationPolicyCatalog? placement=null)
{
    public OpponentView Opponents(string account,int stageId)
    {
        if (stageId<=0) throw new GameFault(400,"invalid_stage");
        var view=Evaluate(reader.Read(account),catalog.Campaign());
        if (view.Status!="ok") throw new GameFault(409,view.Status);
        if (!view.Chapters.Any(c=>c.Open==true && c.Stages.Any(s=>s.Id==stageId && s.Open==true)))
            throw new GameFault(409,"campaign_locked");
        return catalog.Opponents(stageId,view.ConfigRevision!) ?? throw new GameFault(409,"opponents_unverified");
    }

    public CampaignView Read(string account)
    {
        var policy=catalog.Campaign();
        var state=reader.Read(account,policy?.Rules.SweepItemId);
        var view=Evaluate(state,policy);
        if (view.Status=="ok" && unlocks.LevelSchedule() is { } gates)
        {
            var batch=gates.RequiredLevel(46);
            var single=gates.RequiredLevel(45);
            var quick=gates.RequiredLevel(288);
            foreach (var chapter in view.Chapters)
            for (int i=0;i<chapter.Stages.Length;i++)
            {
                var stage=chapter.Stages[i];
                if (stage.Quote is not {SweepLabel:>0} quote) continue;
                chapter.Stages[i]=stage with {Quote=quote with {
                    Sweep=CheckSweep(state,stage,batch,single,false),
                    QuickSweep=chapter.Kind==1 && stage.Limit==99 ? CheckSweep(state,stage,quick,null,true) : null
                }};
            }
        }
        if (view.Milestone is not { } milestone) return view;
        var revision=ClaimRevision(view,catalog.DirectUse(),unlocks.FindUnlock(62));
        return view with { Milestone=milestone with { ClaimRevision=revision } };
    }

    // CopyInfo._sweep10 checks 46 then 45 and requests a single run first.
    // _quickSweep checks 288 and stars before stamina. Its batch is server-defined.
    private static SweepCheck CheckSweep(CampaignSnapshot state,CampaignStage stage,int? first,int? second,bool quick)
    {
        if (first==null) return new("unlock_unverified");
        if (state.Level<first) return new("level_locked",first);
        if (!quick)
        {
            if (second==null) return new("unlock_unverified");
            if (state.Level<second) return new("level_locked",second);
        }
        if (quick && stage.Stars<3) return new("three_stars_required");
        if (stage.Quote!.Affordable!=true) return new("insufficient_execution");
        if (stage.Stars<3) return new("three_stars_required");
        if (!quick && state.HasSweepTicket!=true)
            return new(state.HasSweepTicket==false ? "ticket_missing" : "ticket_unverified");
        return new("drops_unverified");
    }

    // Node 62 is a clear gate, not a visibility gate. An explicit reviewed
    // association is required in addition to the display tuple from the client.
    private static string? ClaimRevision(CampaignView view,
        (string Revision,Dictionary<int,DirectUseRule> Rules)? policy,UnlockRule? gate)
    {
        if (view.Milestone is not { } m || view.Completed<m.Chapters ||
            gate is not { RequiredStage:int stage, RequiredLevel:null, RequiredVip:null } ||
            !view.Chapters.Any(c=>c.Open==true && c.Stages.Take(c.Passed).Any(s=>s.Id==stage)) ||
            policy is not { } direct || !direct.Rules.TryGetValue(m.ItemId,out var rule) ||
            rule.Mode!="fixedUnrestricted" || rule.DelayDays!=null || rule.Limit(view.Level,1)!=1 ||
            rule.CampaignChapters?.Contains(m.Chapters)!=true) return null;
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{view.ConfigRevision}/{direct.Revision}/{gate.Revision}")));
    }

    public CampaignReceipt Claim(string account,ClaimCampaign request)
    {
        if (request.Chapters<=2 || request.ClaimRevision?.Length!=64)
            throw new GameFault(400,"invalid_campaign_claim");
        var source=catalog.Campaign();
        var direct=catalog.DirectUse();
        var gate=unlocks.FindUnlock(62);
        return inventory.ClaimCampaign(account,request,direct?.Rules,state=>
        {
            var view=Evaluate(state,source);
            if (view.Status!="ok") throw new GameFault(409,view.Status);
            if (view.Milestone is not { } next || next.Chapters!=request.Chapters)
                throw new GameFault(409,"campaign_milestone_changed");
            if (view.Completed<next.Chapters) throw new GameFault(409,"campaign_locked");
            string revision=ClaimRevision(view,direct,gate) ?? throw new GameFault(409,"campaign_reward_unverified");
            if (revision!=request.ClaimRevision) throw new GameFault(409,"catalog_changed");
            return next.ItemId;
        });
    }

    // BaseCopyInfoSprite._refreshAddTimes displays the unadjusted batch
    // when zero runs are affordable. That label is not a purchase or a grant.
    private static StageQuote? Quote(StageRule rule,int kind,CampaignSnapshot state,int? remaining,int? stars)
    {
        if (rule.Id==100001 || rule.WinCost is not int cost || cost<0 ||
            rule.EntryCost<0 || rule.EntryCost>cost || rule.RequiredLevel<0) return null;
        int? label=null;
        bool? affordable=null;
        if (state.Execution is long balance && balance>=0)
        {
            affordable=balance>=cost;
            if (cost>0 && remaining is >0 && stars>0)
            {
                long possible=balance/cost;
                label=(int)Math.Min(10,possible==0 ? remaining.Value : Math.Min(possible,remaining.Value));
            }
        }
        var amount=kind==1 && state.Level>0 && rule.NormalPlayerReward is int reward && reward>=0
            ? HeroProgression.CampaignReward(state.Level,reward).ToString(System.Globalization.CultureInfo.InvariantCulture)
            : null;
        return new(cost,rule.EntryCost,rule.RequiredLevel,affordable,label){PlayerExp=amount};
    }

    public static CampaignView Evaluate(CampaignSnapshot state, (string Revision, CampaignRules Rules)? policy)
    {
        CampaignView Unknown(string code) => new(state.Revision,policy?.Revision,code,state.Level,null,null,[]);
        if (state.Claimed is not int claimed) return Unknown("progress_unavailable");
        if (policy is not { } source) return Unknown("campaign_unverified");
        if (state.CatalogRevision!=source.Revision &&
            (state.CatalogRevision!=null || state.Passed.Count!=0 || claimed!=0))
            return Unknown("catalog_changed");
        var rules=source.Rules;
        var byId=rules.Chapters.ToDictionary(c=>c.Id);
        var passed=new Dictionary<int,int>(state.Passed);
        if (passed.Any(p=>!byId.TryGetValue(p.Key,out var c) || p.Value<0 || p.Value>c.Stages.Length))
            return Unknown("progress_mismatch");

        // CopyData.parseCopyInfo handles the empty list separately for each kind.
        if (!passed.Keys.Any(id=>id!=1000 && byId[id].Kind==1))
        {
            // parseCopyInfo replaces the whole list when 1000 is its only key.
            passed[1000]=0;
            passed.TryAdd(1001,0);
        }
        if (!passed.Keys.Any(id=>byId[id].Kind==2)) passed.Add(2001,0);
        bool Finished(int id) => passed.GetValueOrDefault(id)==byId[id].Stages.Length;
        var completedIds=passed.Keys.Where(Finished).ToArray();
        int completed=completedIds.Count(id=>byId[id].Kind==1);
        // CopyData._caleAllNextCopy visits only the last available stage, and
        // follows links only when it has a star. Never propagate a new clear.
        var stageLinks=new HashSet<int>();
        foreach (var id in completedIds)
        {
            var chapter=byId[id];
            foreach (var next in chapter.Opens??[])
                if ((byId[next].Requires??[]).All(Finished)) passed.TryAdd(next,0);
            stageLinks.UnionWith(chapter.Stages[^1].Opens??[]);
        }
        CampaignProgress? milestone=null;
        if (rules.Milestones is { } rewards)
        {
            if (claimed>rewards.Length || claimed>0 && completed<rewards[claimed-1].Chapters)
                return Unknown("progress_mismatch");
            if (claimed<rewards.Length)
            {
                var next=rewards[claimed];
                // CopySelectPanel.addData2RewardImg excludes two introductory chapters.
                milestone=new(claimed+1,next.Chapters,next.ItemId,next.Icon,
                    Math.Max(0,Math.Min(completed,next.Chapters)-2),next.Chapters-2);
            }
        }
        var result=new List<CampaignChapter>();
        int knownScores=0,knownCounters=0;
        foreach (var c in rules.Chapters)
        {
            // CopyData.checkCopyChapterHasOpen uses level OR peak force, after prerequisite checks.
            bool? open=false;
            bool linked=c.Stages.Any(s=>stageLinks.Contains(s.Id));
            if ((passed.ContainsKey(c.Id) || linked) && (c.Requires??[]).All(Finished))
            {
                if (state.Level>=c.Level) open=true;
                else if (c.PeakForce is >0) open=state.PeakForce is null ? null : state.PeakForce>=c.PeakForce;
            }
            int done=passed.GetValueOrDefault(c.Id);
            int? total=0;
            var stages=new CampaignStage[c.Stages.Length];
            for (int i=0;i<stages.Length;i++)
            {
                var stage=c.Stages[i];
                int? remaining=null;
                if (state.Attempts.TryGetValue(stage.Id,out var counter))
                {
                    knownCounters++;
                    long available=(counter.Resets+1L)*stage.Limit-counter.Passes;
                    if (counter.ChapterId!=c.Id || available is <0 or >int.MaxValue)
                        return Unknown("progress_mismatch");
                    remaining=(int)available;
                }
                // pass_strongh grants visibility through the first unpassed stage.
                bool visible=passed.ContainsKey(c.Id) && i<=done || stageLinks.Contains(stage.Id);
                if (state.DailyUntil!=null && visible && open==true && stage.Id!=100001)
                    remaining??=stage.Limit;
                state.Best.TryGetValue(stage.Id,out var best);
                if (best!=null)
                {
                    if (best.ChapterId!=c.Id || best.ConfigRevision!=source.Revision ||
                        stage.MaxStars==null || best.Stars>stage.MaxStars || i>=done ||
                        (c.Kind==1 ? best.Bits!=0 : best.Stars!=System.Numerics.BitOperations.PopCount((uint)best.Bits)))
                        return Unknown("progress_mismatch");
                    knownScores++;
                    total+=best.Stars;
                }
                else if (i<done) total=null; // Missing pre-migration history is not a zero-star clear.
                stages[i]=new(stage.Id,visible ? open : false,stage.Limit,remaining,best?.Stars,
                    c.Kind==2 ? best?.Bits : null,stage.MaxStars,
                    visible && open==true ? Quote(stage,c.Kind,state,remaining,best?.Stars) : null);
            }
            result.Add(new(c.Id,c.Kind,open,done,stages,total,c.Scores));
        }
        if (knownScores!=state.Best.Count || knownCounters!=state.Attempts.Count)
            return Unknown("progress_mismatch");
        return new(state.Revision,source.Revision,"ok",state.Level,completed,milestone,result.ToArray())
            {SweepRevision=rules.SweepRevision,AttemptsValidUntil=state.DailyUntil,
                ServerTime=state.DailyUntil.HasValue ? state.ServerTime : null};
    }
}
