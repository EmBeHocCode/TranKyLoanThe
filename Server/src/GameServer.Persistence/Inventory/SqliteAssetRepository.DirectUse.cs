using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed partial class SqliteAssetRepository
{
    public DirectUseResult Use(string account,UseDirectItem request,string? revision,DirectUseRule? rule) =>
        Write<DirectUseResult>(account,request.RequestId,request.Revision,"direct_use",JsonSerializer.Serialize(request),
            revision,(db,tx,id,level)=>
            {
                if (revision==null || rule==null || rule.TemplateId!=request.TemplateId)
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
                using var query=Command(db,tx,"SELECT quantity FROM inventory_stacks WHERE character_id=$id AND item_template_id=$item",
                    ("$id",id),("$item",request.TemplateId));
                var held=(long?)query.ExecuteScalar()??0;
                if (held<request.Count) throw new GameFault(409,"item_limit");
                foreach (int bag in rule.UseBagIds??[])
                    RequireSpace(db,tx,id,DirectUseRule.Bag(bag),1);
                if (request.Count<1 || request.Count>rule.Limit(level,held)) throw new GameFault(409,"direct_use_locked");
                long remaining=held-request.Count;
                Execute(db,tx,remaining==0
                    ? "DELETE FROM inventory_stacks WHERE character_id=$id AND item_template_id=$item"
                    : "UPDATE inventory_stacks SET quantity=$left WHERE character_id=$id AND item_template_id=$item",
                    ("$id",id),("$item",request.TemplateId),("$left",remaining));
                var key=request.RequestId.ToString("N");
                Execute(db,tx,"INSERT INTO asset_changes VALUES($id,$key,'item',$item,0,$delta)",
                    ("$id",id),("$key",key),("$item",request.TemplateId),("$delta",-request.Count));
                var credits=new List<CurrencyCredit>();
                var items=new List<ItemStack>();
                foreach (var p in prizes)
                {
                    long amount=(long)p.Amount*request.Count;
                    if (p.Type==5 || (p.Type==4 && p.TemplateId is >100000 and <=180000))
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
                    else if (p.Type==4) items.Add(new(p.TemplateId,amount));
                    else credits.Add(new(p.Type switch {1=>"copper",2=>"gold",14=>"execution",
                        _=>throw new GameFault(409,"direct_use_unverified")},amount));
                }
                var hash=Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {request,credits,items})));
                SqliteRewardRepository.Credit(db,tx,id,
                    [("$id",id),("$kind","direct_use"),("$key",key),("$period","once")],hash,credits,items);
                return new(request.Revision+1,request.TemplateId,request.Count,remaining);
            });
}
