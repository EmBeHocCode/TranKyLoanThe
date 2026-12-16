using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Campaign;

public sealed class CampaignService(SqliteCampaignReader reader, AssetCatalog catalog)
{
    public CampaignView Read(string account) => Evaluate(reader.Read(account),catalog.Campaign());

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
            var stages=new CampaignStage[c.Stages.Length];
            for (int i=0;i<stages.Length;i++)
            {
                var stage=c.Stages[i];
                int? remaining=null;
                if (state.Attempts.TryGetValue(stage.Id,out var counter))
                {
                    long available=(counter.Resets+1L)*stage.Limit-counter.Passes;
                    if (counter.ChapterId!=c.Id || available is <0 or >int.MaxValue)
                        return Unknown("progress_mismatch");
                    remaining=(int)available;
                }
                // pass_strongh grants visibility through the first unpassed stage.
                bool visible=passed.ContainsKey(c.Id) && i<=done || stageLinks.Contains(stage.Id);
                stages[i]=new(stage.Id,visible ? open : false,stage.Limit,remaining);
            }
            result.Add(new(c.Id,c.Kind,open,done,stages));
        }
        if (result.Sum(c=>c.Stages.Count(s=>s.Remaining.HasValue))!=state.Attempts.Count)
            return Unknown("progress_mismatch");
        return new(state.Revision,source.Revision,"ok",state.Level,completed,milestone,result.ToArray());
    }
}
