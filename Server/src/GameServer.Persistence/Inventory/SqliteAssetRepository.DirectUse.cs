using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed partial class SqliteAssetRepository
{
    public DirectUseResult Use(string account,UseDirectItem request,string? revision,
        IReadOnlyDictionary<int,DirectUseRule>? rules) =>
        Write<DirectUseResult>(account,request.RequestId,request.Revision,"direct_use",JsonSerializer.Serialize(request),
            revision,(db,tx,id,level)=>
            {
                return Consume(db,tx,account,id,level,request,revision,rules);
            });

    public BoxReceipt OpenBoxes(string account,OpenBoxes request,
        (string Revision,Dictionary<int,DirectUseRule> Rules,BoxPolicy? Boxes)? policy) =>
        Write<BoxReceipt>(account,request.RequestId,request.Revision,"open_boxes",JsonSerializer.Serialize(request),
            policy?.Revision,(db,tx,id,level)=>
            {
                if (policy is not {Boxes:{ } boxes} current) throw new GameFault(409,"boxes_unverified");
                if (current.Revision!=request.ConfigRevision) throw new GameFault(409,"catalog_changed");
                var owned=new List<ItemStack>();
                using (var query=Command(db,tx,"""
                    SELECT item_template_id,quantity FROM inventory_stacks WHERE character_id=$id
                    """,("$id",id)))
                using (var rows=query.ExecuteReader())
                    while (rows.Read()) owned.Add(new(rows.GetInt32(0),rows.GetInt64(1)));
                // Freeze all counts before opening. A box may award another selected
                // template and that new quantity must stay in the bag.
                var preview=boxes.Preview(owned,level,current.Rules);
                if (preview.Length==0 || !preview.SequenceEqual(request.Stacks))
                    throw new GameFault(409,"box_preview_changed");
                // A single click has one clock boundary, even across several
                // eligible stacks. Preview accepts only fixed rewards.
                if (preview.Any(s=>current.Rules[s.TemplateId].Rewards.Any(p=>p.Type==14)))
                    SettleBeforeExecutionCredit(db,tx,account,(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds());
                foreach (var stack in preview)
                    Consume(db,tx,account,id,level,new(stack.TemplateId,checked((int)stack.Quantity),
                        request.Revision,current.Revision,request.RequestId),current.Revision,current.Rules,true);
                return new(request.Revision+1,preview.Length,preview.Sum(s=>s.Quantity));
            });

    // CopyProxy receives one box and immediately uses it. A failed use must
    // revert the grant, the milestone index and every downstream asset.
    public CampaignReceipt ClaimCampaign(string account,ClaimCampaign request,
        IReadOnlyDictionary<int,DirectUseRule>? rules,Func<CampaignSnapshot,int> authorize) =>
        Write<CampaignReceipt>(account,request.RequestId,request.Revision,"campaign_claim",
            JsonSerializer.Serialize(request),request.ClaimRevision,(db,tx,id,level)=>
            {
                var time=clock??TimeProvider.System;
                var state=SqliteCampaignReader.Read(db,tx,account,time);
                int item=authorize(state);
                string milestone=request.Chapters.ToString(System.Globalization.CultureInfo.InvariantCulture);
                using var previous=Command(db,tx,"""
                    SELECT 1 FROM reward_grants WHERE character_id=$id AND source_kind='campaign'
                    AND source_key=$chapter AND period_key='once'
                    """,("$id",id),("$chapter",milestone));
                if (previous.ExecuteScalar()!=null) throw new GameFault(409,"already_claimed");
                var hash=Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
                    new {request.Chapters,request.ClaimRevision,item})));
                SqliteRewardRepository.Credit(db,tx,id,
                    [("$id",id),("$kind","campaign"),("$key",milestone),("$period","once")],
                    hash,[],[new(item,1)],time.GetUtcNow().ToUnixTimeSeconds());
                Consume(db,tx,account,id,level,new(item,1,request.Revision,request.ClaimRevision,request.RequestId),
                    request.ClaimRevision,rules);
                Execute(db,tx,"UPDATE campaign_state SET claimed_milestones=claimed_milestones+1 WHERE character_id=$id",
                    ("$id",id));
                return new(request.Revision+1,request.Chapters,item);
            });

    // Natural recovery is capped. UserData.addExecution grants the entire item
    // reward after that cap. As with a victory, Write owns the single revision.
    private void SettleBeforeExecutionCredit(SqliteConnection db,SqliteTransaction tx,string account,long now) =>
        recovery?.Settle(db,tx,account,now,revisionHandledByCaller:true);

    private DirectUseResult Consume(SqliteConnection db,SqliteTransaction tx,string account,long id,int level,
        UseDirectItem request,string? revision,IReadOnlyDictionary<int,DirectUseRule>? rules,bool batch=false)
    {
        var rule=rules?.GetValueOrDefault(request.TemplateId);
        if (revision==null || rules==null || rule==null || rule.TemplateId!=request.TemplateId)
            throw new GameFault(409,"direct_use_unverified");
        if (revision!=request.ConfigRevision) throw new GameFault(409,"catalog_changed");
        var prizes=rule.Rewards;
        if (rule.Mode=="choice")
        {
            if (request.ChoiceIndex is not int index || index<0 || index>=prizes.Length)
                throw new GameFault(400,"invalid_choice");
            prizes=[prizes[index]];
        }
        else if (request.ChoiceIndex!=null) throw new GameFault(400,"invalid_choice");
        long now=(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds();
        long day=GameCalendar.GameDay(now);
        long held;
        long? acquired=null,expires=null;
        using (var query=Command(db,tx,request.LotId==null
            ? "SELECT quantity,NULL,NULL FROM inventory_stacks WHERE character_id=$id AND item_template_id=$item"
            : "SELECT quantity,acquired_at,expires_at FROM inventory_lots WHERE character_id=$id AND item_template_id=$item AND id=$lot",
            ("$id",id),("$item",request.TemplateId),("$lot",request.LotId)))
        using (var row=query.ExecuteReader())
        {
            if (!row.Read()) throw new GameFault(409,"item_limit");
            held=row.GetInt64(0);
            if (!row.IsDBNull(1)) acquired=row.GetInt64(1);
            if (!row.IsDBNull(2)) expires=row.GetInt64(2);
        }
        if (held<request.Count) throw new GameFault(409,"item_limit");
        int used=0;
        if (rule.DailyLimit!=null)
        {
            using var daily=Command(db,tx,"""
                SELECT COUNT(*) FROM item_daily_uses WHERE character_id=$id AND game_day=$day AND item_template_id=$item
                """,("$id",id),("$day",day),("$item",request.TemplateId));
            used=Convert.ToInt32(daily.ExecuteScalar());
        }
        if (rule.TimeBlock(now,acquired,expires,used) is string error) throw new GameFault(409,error);
        foreach (int bag in rule.UseBagIds??[])
            RequireSpace(db,tx,id,DirectUseRule.Bag(bag),1);
        if (request.Count<1 || request.Count>rule.Limit(level,held)) throw new GameFault(409,"direct_use_locked");
        if (!batch && prizes.Any(p=>p.Type==14)) SettleBeforeExecutionCredit(db,tx,account,now);
        long remaining=held-request.Count;
        if (request.LotId!=null)
            Execute(db,tx,"UPDATE inventory_lots SET quantity=$left WHERE character_id=$id AND id=$lot",
                ("$id",id),("$lot",request.LotId),("$left",remaining));
        else Execute(db,tx,remaining==0
            ? "DELETE FROM inventory_stacks WHERE character_id=$id AND item_template_id=$item"
            : "UPDATE inventory_stacks SET quantity=$left WHERE character_id=$id AND item_template_id=$item",
            ("$id",id),("$item",request.TemplateId),("$left",remaining));
        var key=request.RequestId.ToString("N");
        if (rule.DailyLimit!=null)
            Execute(db,tx,"INSERT INTO item_daily_uses VALUES($id,$key,$item,$day)",
                ("$id",id),("$key",key),("$item",request.TemplateId),("$day",day));
        Execute(db,tx,"INSERT INTO asset_changes VALUES($id,$key,'item',$item,$lot,$delta)",
            ("$id",id),("$key",key),("$item",request.TemplateId),("$lot",request.LotId??0),("$delta",-request.Count));
        var rights=new List<WardrobeCredit>();
        var credits=new List<CurrencyCredit>();
        var items=new List<ItemStack>();
        foreach (var p in prizes)
        {
            long amount=(long)p.Amount*request.Count;
            if (p.Type==26)
            {
                if (batch || rule.WardrobeRevision is not {Length:64} || prizes.Length!=1 || amount!=1)
                    throw new GameFault(409,"fashion_single_only");
                rights.Add(new(p.TemplateId,0,rule.WardrobeRevision));
            }
            else if (p.Type==5 || (p.Type==4 && p.TemplateId is >100000 and <=180000))
            {
                var kind=p.Type==5 ? "hero" : "equipment";
                if (amount>int.MaxValue) throw new GameFault(409,"bag_full");
                RequireSpace(db,tx,id,kind,(int)amount);
                for (int i=0;i<amount;i++)
                {
                    long instance=CreateInstance(db,tx,id,kind,p.TemplateId,p.PrototypeId,p.InitialLevel);
                    Execute(db,tx,"INSERT INTO asset_changes VALUES($id,$key,$kind,$item,$instance,1)",
                        ("$id",id),("$key",key),("$kind",kind),("$item",p.TemplateId),("$instance",instance));
                }
            }
            else if (p.Type==4) items.Add(new(p.TemplateId,amount,
                TrackAcquisition:rules.GetValueOrDefault(p.TemplateId)?.DelayDays!=null));
            else credits.Add(new(p.Type switch {1=>"copper",2=>"gold",14=>"execution",
                _=>throw new GameFault(409,"direct_use_unverified")},amount));
        }
        var hash=Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {request,credits,items})));
        var grantKey=batch ? FormattableString.Invariant($"{key}/{request.TemplateId}") : key;
        (string,object?)[] origin=[("$id",id),("$kind",batch ? "open_boxes" : "direct_use"),
            ("$key",grantKey),("$period","once")];
        SqliteRewardRepository.Credit(db,tx,id,origin,hash,credits,items,now);
        SqliteRewardRepository.CreditWardrobe(db,tx,id,origin,rights,now);
        return new(request.Revision+1,request.TemplateId,request.Count,remaining);
    }
}
