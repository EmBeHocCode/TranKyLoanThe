using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed partial class SqliteAssetRepository(SqliteDatabase database,TimeProvider? clock=null,
    SqliteExecutionClock? recovery=null)
{
    private static (long Id, long Revision, int Level) Owner(SqliteConnection db, SqliteTransaction tx, string account)
    {
        using var query = Command(db, tx, "SELECT id,revision,level FROM characters WHERE account_id=$account",
            ("$account",account));
        using var row = query.ExecuteReader();
        if (!row.Read()) throw new GameFault(404,"missing_character");
        return (row.GetInt64(0),row.GetInt64(1),row.GetInt32(2));
    }

    internal static int? Capacity(SqliteConnection db, SqliteTransaction tx, long id, string kind)
    {
        using var query = Command(db, tx, "SELECT capacity FROM character_bag_limits WHERE character_id=$id AND bag=$kind",
            ("$id",id), ("$kind",kind));
        return query.ExecuteScalar() is long n ? checked((int)n) : null;
    }

    private static int? FreeSlots(SqliteConnection db, SqliteTransaction tx, long id, string kind, int? limit)
    {
        if (!limit.HasValue) return null;
        using var query = Command(db, tx, kind == "hero"
            ? "SELECT count(*) FROM hero_instances WHERE character_id=$id"
            : "SELECT count(*) FROM equipment_instances WHERE character_id=$id AND hero_id IS NULL", ("$id",id));
        return (int)Math.Max(0,limit.Value - (long)query.ExecuteScalar()!);
    }

    internal static void RequireSpace(SqliteConnection db, SqliteTransaction tx, long id, string kind, int count)
    {
        var free = FreeSlots(db,tx,id,kind,Capacity(db,tx,id,kind)) ?? throw new GameFault(409,"capacity_unverified");
        if (count > free) throw new GameFault(409,"bag_full");
    }

    public LevelInputs ReadLevelInputs(string account, long heroId)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred:true);
        var owner = Owner(db,tx,account);
        var state = ReadLevelInputs(db,tx,owner,heroId) with {LotQuantities=LotQuantities(db,tx,owner.Id)};
        tx.Commit();
        return state;
    }

    // BagData.getNumByTempId sums all positive lots. Display only. Payment must
    // keep using permanent quantities until the spend order is verified.
    private static Dictionary<int,decimal> LotQuantities(SqliteConnection db,SqliteTransaction tx,long owner)
    {
        var result=new Dictionary<int,decimal>();
        using var query=Command(db,tx,"""
            SELECT item_template_id,quantity FROM inventory_lots WHERE character_id=$id AND quantity>0
            """,("$id",owner));
        using var rows=query.ExecuteReader();
        while (rows.Read())
        {
            int tid=rows.GetInt32(0);
            result[tid]=result.GetValueOrDefault(tid)+rows.GetInt64(1);
        }
        return result;
    }

    private static LevelInputs ReadLevelInputs(SqliteConnection db, SqliteTransaction tx,
        (long Id,long Revision,int Level) owner, long heroId)
    {
        using var hero = Command(db,tx,"SELECT template_id,is_main,level,exp FROM hero_instances WHERE character_id=$id AND id=$hero",
            ("$id",owner.Id), ("$hero",heroId));
        var quantities = new Dictionary<int,long>();
        LevelInputs state;
        using (var row=hero.ExecuteReader())
        {
            if (!row.Read()) throw new GameFault(404,"hero_unavailable");
            state = new(owner.Level,row.GetInt32(0),row.GetBoolean(1),row.GetInt32(2),row.GetInt64(3),quantities,owner.Revision);
        }
        using var items = Command(db,tx,"SELECT item_template_id,quantity FROM inventory_stacks WHERE character_id=$id", ("$id",owner.Id));
        using (var rows=items.ExecuteReader())
            while (rows.Read()) quantities.Add(rows.GetInt32(0),rows.GetInt64(1));
        return state;
    }

    public LevelResult LevelUp(string account, LevelHero request, Func<LevelInputs,LevelOffer> select) =>
        Write<LevelResult>(account,request.RequestId,request.Revision,"hero_level",JsonSerializer.Serialize(request),
            request.ConfigRevision,(db,tx,id,level) =>
            {
                var before=ReadLevelInputs(db,tx,(id,request.Revision,level),request.HeroId);
                var offer=select(before);
                var key=request.RequestId.ToString("N");
                foreach (var (item,count) in offer.ItemCost)
                {
                    using var pay=Command(db,tx,before.Quantities.GetValueOrDefault(item)==count
                        ? "DELETE FROM inventory_stacks WHERE character_id=$id AND item_template_id=$item AND quantity=$n"
                        : "UPDATE inventory_stacks SET quantity=quantity-$n WHERE character_id=$id AND item_template_id=$item AND quantity>$n",
                        ("$id",id),("$item",item),("$n",count));
                    if (pay.ExecuteNonQuery()!=1) throw new GameFault(409,"item_limit");
                    Execute(db,tx,"INSERT INTO asset_changes VALUES($id,$key,'item',$item,0,$delta)",
                        ("$id",id),("$key",key),("$item",item),("$delta",-count));
                }
                using var update=Command(db,tx,"""
                    UPDATE hero_instances SET level=$next,exp=$total,revision=revision+1
                    WHERE character_id=$id AND id=$hero AND is_main=0 AND level=$old AND exp=$exp
                    """,("$id",id),("$hero",request.HeroId),("$old",before.Level),("$exp",before.TotalExp),
                    ("$next",offer.TargetLevel),("$total",offer.TotalExp));
                if (update.ExecuteNonQuery()!=1) throw new GameFault(409,"stale_profile");
                Execute(db,tx,"""
                    INSERT INTO hero_level_changes VALUES($id,$key,$hero,$tid,$mode,$old,$next,$exp,$total)
                    """,("$id",id),("$key",key),("$hero",request.HeroId),("$tid",before.TemplateId),
                    ("$mode",offer.Mode),("$old",before.Level),("$next",offer.TargetLevel),
                    ("$exp",before.TotalExp),("$total",offer.TotalExp));
                return new(request.Revision+1,request.HeroId,before.Level,offer.TargetLevel,offer.TotalExp,offer.ItemCost,
                    offer.TotalExp-before.TotalExp);
            });

    public OwnedAssets Read(string account, string? revision, IReadOnlyDictionary<int,FragmentRule> rules,
        BagPolicy? bags = null)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred:true);
        var owner = Owner(db,tx,account);
        var heroes = Capacity(db,tx,owner.Id,"hero");
        var equipment = Capacity(db,tx,owner.Id,"equipment");
        var heroSpace = FreeSlots(db,tx,owner.Id,"hero",heroes);
        var equipmentSpace = FreeSlots(db,tx,owner.Id,"equipment",equipment);
        // HeroFragment.getFormationPos looks up the product in HeroFormationData.htidMap_pos.
        // Keep the marker and quantities on the same snapshot, including after a replacement.
        var deployed = new HashSet<int>();
        using (var query = Command(db,tx,"""
            SELECT h.template_id,h.prototype_id FROM formation_slots f
            JOIN hero_instances h ON h.id=f.hero_instance_id AND h.character_id=f.character_id
            WHERE f.character_id=$id AND f.mode='main'
            """, ("$id",owner.Id)))
        using (var rows = query.ExecuteReader())
            while (rows.Read())
            {
                deployed.Add(rows.GetInt32(0));
                deployed.Add(rows.GetInt32(1));
            }
        var fragments = new List<FragmentStack>();
        using (var query = Command(db,tx,"SELECT item_template_id,quantity FROM inventory_stacks WHERE character_id=$id ORDER BY 1",
                   ("$id",owner.Id)))
        using (var rows = query.ExecuteReader())
            while (rows.Read())
            {
                if (!rules.TryGetValue(rows.GetInt32(0),out var r)) continue;
                bool ready = r.Required > 0 && r.Kind switch
                {
                    "hero" => heroes.HasValue && r.PrototypeId > 0,
                    "equipment" => equipment.HasValue,
                    "item" => true,
                    _ => false
                };
                fragments.Add(new(r.SourceId,rows.GetInt64(1),r.Kind,r.TargetId,r.Required,ready)
                    {
                        OnFormation=r.Kind=="hero" && deployed.Contains(r.TargetId),
                        FreeSlots=r.Kind switch { "hero"=>heroSpace, "equipment"=>equipmentSpace, _=>null }
                    });
            }
        var gear = new List<EquipmentEntry>();
        using (var query = Command(db,tx,"""
            SELECT e.id,e.template_id,e.level,e.hero_id,e.position,e.revision,COALESCE(r.progress_level,0),COALESCE(r.total_exp,0)
            FROM equipment_instances e LEFT JOIN equipment_refinement r ON r.equipment_id=e.id
            WHERE e.character_id=$id ORDER BY e.id
            """, ("$id",owner.Id)))
        using (var rows = query.ExecuteReader())
            while (rows.Read())
                gear.Add(new(rows.GetInt64(0),rows.GetInt32(1),rows.IsDBNull(2) ? null : rows.GetInt32(2),
                    rows.IsDBNull(3) ? null : rows.GetInt64(3),rows.IsDBNull(4) ? null : rows.GetInt32(4),rows.GetInt64(5))
                    { RefinementLevel=rows.GetInt32(6), RefinementTotalExp=rows.GetInt64(7) });
        var quotes = bags==null ? [] : Quotes(db,tx,owner.Id,bags);
        tx.Commit();
        return new(owner.Revision,revision,fragments,gear,heroes,equipment) { BagQuotes=quotes };
    }

    // Receipts are scoped by the authenticated character. A retry replays the
    // committed result even if the active rules or the character have changed.
    private T Write<T>(string account, Guid request, long revision, string operation, string fingerprint,
        string? config, Func<SqliteConnection,SqliteTransaction,long,int,T> apply)
    {
        if (request == Guid.Empty || revision < 1) throw new GameFault(400,"invalid_request");
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred:false);
        var owner = Owner(db,tx,account);
        var key = request.ToString("N");
        using (var query = Command(db,tx,"SELECT operation,fingerprint,result_json FROM asset_receipts WHERE character_id=$id AND request_id=$key",
                   ("$id",owner.Id), ("$key",key)))
        using (var row = query.ExecuteReader())
            if (row.Read())
            {
                if (row.GetString(0) != operation || row.GetString(1) != fingerprint)
                    throw new GameFault(409,"request_conflict");
                return JsonSerializer.Deserialize<T>(row.GetString(2))!;
            }
        if (revision != owner.Revision) throw new GameFault(409,"stale_profile");
        var result = apply(db,tx,owner.Id,owner.Level);
        Execute(db,tx,"""
            UPDATE characters SET revision=revision+1 WHERE id=$id;
            INSERT INTO asset_receipts VALUES($id,$key,$fingerprint,$operation,$config,$result,$time);
            """, ("$id",owner.Id), ("$key",key), ("$fingerprint",fingerprint), ("$operation",operation),
            ("$config",config), ("$result",JsonSerializer.Serialize(result)), ("$time",(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds()));
        tx.Commit();
        return result;
    }

    public CompositionResult Compose(string account, ComposeFragments request, string? config, FragmentRule? rule,
        bool trackAcquisition=false) =>
        Write<CompositionResult>(account,request.RequestId,request.Revision,"compose",JsonSerializer.Serialize(request),config,
            (db,tx,id,_) =>
            {
                if (config == null || config != request.ConfigRevision) throw new GameFault(409,"catalog_changed");
                if (rule is null || rule.SourceId != request.TemplateId || rule.Required is not > 0 ||
                    (rule.Kind == "hero" && rule.PrototypeId is not > 0))
                    throw new GameFault(409,"recipe_unverified");
                if (request.Count is < 1 or > ComposeFragments.Maximum) throw new GameFault(400,"invalid_quantity");
                long spent = checked((long)rule.Required.Value * request.Count);
                long held;
                using (var query = Command(db,tx,"SELECT quantity FROM inventory_stacks WHERE character_id=$id AND item_template_id=$tid",
                           ("$id",id), ("$tid",rule.SourceId)))
                    held = (long?)query.ExecuteScalar() ?? 0;
                if (held < spent) throw new GameFault(409,"insufficient_fragments");
                if (rule.Kind != "item") RequireSpace(db,tx,id,rule.Kind,request.Count);
                Execute(db,tx,held == spent
                    ? "DELETE FROM inventory_stacks WHERE character_id=$id AND item_template_id=$tid"
                    : "UPDATE inventory_stacks SET quantity=quantity-$spent WHERE character_id=$id AND item_template_id=$tid",
                    ("$id",id), ("$tid",rule.SourceId), ("$spent",spent));
                Change("item",rule.SourceId,0,-spent);
                var instances = new List<long>();
                if (rule.Kind=="item" && trackAcquisition)
                {
                    var key=request.RequestId.ToString("N");
                    var hash=Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
                        JsonSerializer.SerializeToUtf8Bytes(new {request,rule})));
                    SqliteRewardRepository.Credit(db,tx,id,
                        [("$id",id),("$kind","compose"),("$key",key),("$period","once")],
                        hash,[],[new(rule.TargetId,request.Count,TrackAcquisition:true)],
                        (clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds());
                    using var created=Command(db,tx,"""
                        SELECT id FROM inventory_lots WHERE character_id=$id AND item_template_id=$item
                            AND source_kind='compose' AND source_key=$key AND period_key='once'
                        """,("$id",id),("$item",rule.TargetId),("$key",key));
                    var lot=(long)created.ExecuteScalar()!;
                    Change("item",rule.TargetId,lot,request.Count);
                    instances.Add(lot);
                }
                else if (rule.Kind == "item")
                {
                    using var credit = Command(db,tx,"""
                        INSERT INTO inventory_stacks VALUES($id,$tid,$n)
                        ON CONFLICT(character_id,item_template_id) DO UPDATE SET quantity=quantity+$n
                        WHERE quantity<=9223372036854775807-$n RETURNING quantity
                        """, ("$id",id), ("$tid",rule.TargetId), ("$n",request.Count));
                    if (credit.ExecuteScalar() is null) throw new GameFault(409,"balance_limit");
                    Change("item",rule.TargetId,0,request.Count);
                }
                else for (var i=0; i<request.Count; i++)
                {
                    var instance = CreateInstance(db,tx,id,rule.Kind,rule.TargetId,rule.PrototypeId,rule.InitialLevel);
                    instances.Add(instance);
                    Change(rule.Kind,rule.TargetId,instance,1);
                }
                return new(request.Revision+1,rule.SourceId,spent,rule.Kind,rule.TargetId,request.Count,instances);

                void Change(string kind, int template, long instance, long delta) =>
                    Execute(db,tx,"INSERT INTO asset_changes VALUES($id,$key,$kind,$tid,$instance,$delta)",
                        ("$id",id), ("$key",request.RequestId.ToString("N")), ("$kind",kind), ("$tid",template),
                        ("$instance",instance), ("$delta",delta));
            });

    internal static long CreateInstance(SqliteConnection db, SqliteTransaction tx, long owner,
        string kind, int template, int? prototype, int? initialLevel)
    {
        using var insert = Command(db,tx,kind switch
        {
            "hero" => InsertHeroSql,
            "equipment" => "INSERT INTO equipment_instances(character_id,template_id,level) VALUES($id,$tid,$level) RETURNING id",
            _ => throw new GameFault(409,"recipe_unverified")
        }, ("$id",owner), ("$tid",template), ("$proto",prototype), ("$main",0), ("$level",initialLevel));
        return (long)insert.ExecuteScalar()!;
    }

    internal const string InsertHeroSql = """
        INSERT INTO hero_instances(id,character_id,template_id,prototype_id,is_main)
        VALUES(1+max(coalesce((SELECT max(id) FROM hero_instances),0),
            coalesce((SELECT max(instance_id) FROM asset_changes WHERE kind='hero' AND delta<0),0)),
            $id,$tid,$proto,$main) RETURNING id
        """;

    // Position is the logical arm type. HeroConst.slot2Arm only affects the visual order.
    public EquipmentResult ChangeGear(string account, ChangeEquipment request, string? config,
        IReadOnlyDictionary<int,int> allowed, UnlockRule? unlock) =>
        Write<EquipmentResult>(account,request.RequestId,request.Revision,"equipment",JsonSerializer.Serialize(request),
            config + "/" + unlock?.Revision,(db,tx,id,level) =>
            {
                if (unlock is not { NodeId:3,RequiredLevel:>0,RequiredStage:null,RequiredVip:null })
                    throw new GameFault(503,"equipment_gate_unverified");
                if (level < unlock.RequiredLevel) throw new GameFault(409,"equipment_locked");
                using var target = Command(db,tx,"""
                    SELECT 1 FROM formation_slots WHERE character_id=$id AND mode='main'
                    AND slot=$slot AND hero_instance_id=$hero
                    """, ("$id",id), ("$slot",request.Slot), ("$hero",request.HeroId));
                if (target.ExecuteScalar()==null) throw new GameFault(409,"formation_changed");
                int template;
                long? wearer;
                int? position;
                using (var gear = Command(db,tx,"""
                    SELECT template_id,hero_id,position,revision FROM equipment_instances
                    WHERE character_id=$id AND id=$item
                    """, ("$id",id), ("$item",request.EquipmentId)))
                using (var row=gear.ExecuteReader())
                {
                    if (!row.Read()) throw new GameFault(404,"equipment_unavailable");
                    if (row.GetInt64(3)!=request.EquipmentRevision) throw new GameFault(409,"stale_equipment");
                    template = row.GetInt32(0);
                    wearer = row.IsDBNull(1) ? null : row.GetInt64(1);
                    position = row.IsDBNull(2) ? null : row.GetInt32(2);
                }
                if (request.Equip == true)
                {
                    if (config==null || !allowed.TryGetValue(template,out var type) || type is <1 or >4)
                        throw new GameFault(409,"equipment_not_allowed");
                    if (request.FromSlot is int from)
                    {
                        using var source = Command(db,tx,"""
                            SELECT 1 FROM formation_slots WHERE character_id=$id AND mode='main'
                            AND slot=$slot AND hero_instance_id=$hero
                            """, ("$id",id), ("$slot",from), ("$hero",wearer));
                        if (wearer==null || wearer==request.HeroId || position!=type || source.ExecuteScalar()==null)
                            throw new GameFault(409,"formation_changed");
                    }
                    else if (wearer!=null) throw new GameFault(409,"equipment_in_use");

                    // FormationProxy.onTransferArmingResponse + ArmInfo.addArm unbind the
                    // previous item. They do not swap the two heroes' equipment.
                    if (request.ReplaceId is long old)
                    {
                        // Equipping from the bag frees exactly the space used by the returned item.
                        if (wearer!=null) RequireSpace(db,tx,id,"equipment",1);
                        using var release = Command(db,tx,"""
                            UPDATE equipment_instances SET hero_id=NULL, position=NULL, revision=revision+1
                            WHERE character_id=$id AND hero_id=$hero AND position=$type AND id=$old AND revision=$rev
                            """, ("$id",id), ("$hero",request.HeroId), ("$type",type),
                            ("$old",old), ("$rev",request.ReplaceRevision));
                        if (release.ExecuteNonQuery()!=1) throw new GameFault(409,"stale_equipment");
                    }
                    else
                    {
                        using var occupied = Command(db,tx,"""
                            SELECT 1 FROM equipment_instances WHERE character_id=$id AND hero_id=$hero AND position=$type
                            """, ("$id",id), ("$hero",request.HeroId), ("$type",type));
                        if (occupied.ExecuteScalar()!=null) throw new GameFault(409,"equipment_slot_occupied");
                    }
                    wearer = request.HeroId;
                    position = type;
                }
                else
                {
                    if (wearer!=request.HeroId || position is not (>=1 and <=4))
                        throw new GameFault(409,"equipment_changed");
                    RequireSpace(db,tx,id,"equipment",1);
                    wearer = null;
                    position = null;
                }
                Execute(db,tx,"""
                    UPDATE equipment_instances SET hero_id=$hero,position=$pos,revision=revision+1
                    WHERE character_id=$id AND id=$item
                    """, ("$id",id), ("$item",request.EquipmentId), ("$hero",wearer), ("$pos",position));
                return new(request.Revision+1,request.EquipmentId,request.EquipmentRevision+1,wearer,position)
                    {ReturnedId=request.ReplaceId};
            });

    public RemovalResult Remove(string account, RemoveFromFormation request, string config, int minimumLevel) =>
        Write<RemovalResult>(account,request.RequestId,request.Revision,"formation_remove",JsonSerializer.Serialize(request),config,
            (db,tx,id,level) =>
            {
                if (level < minimumLevel) throw new GameFault(409,"discharge_level_limit");
                using var remove = Command(db,tx,"""
                    DELETE FROM formation_slots WHERE character_id=$id AND mode='main' AND slot=$slot
                    AND hero_instance_id=$hero AND EXISTS (
                        SELECT 1 FROM hero_instances WHERE id=$hero AND character_id=$id AND is_main=0)
                    """, ("$id",id), ("$hero",request.HeroId), ("$slot",request.Slot));
                if (remove.ExecuteNonQuery()!=1) throw new GameFault(409,"formation_changed");
                Execute(db,tx,"DELETE FROM formation_slots WHERE character_id=$id AND mode='battle' AND hero_instance_id=$hero",
                    ("$id",id),("$hero",request.HeroId));
                using var gear = Command(db,tx,"""
                    SELECT count(*),max(position) FROM equipment_instances WHERE character_id=$id AND hero_id=$hero
                    """, ("$id",id), ("$hero",request.HeroId));
                int count;
                using (var rows=gear.ExecuteReader())
                {
                    rows.Read();
                    count=rows.GetInt32(0);
                    if (count>0 && rows.GetInt32(1)>4) throw new GameFault(409,"unequip_required");
                }
                if (count>0)
                {
                    RequireSpace(db,tx,id,"equipment",count);
                    Execute(db,tx,"""
                        UPDATE equipment_instances SET hero_id=NULL,position=NULL,revision=revision+1
                        WHERE character_id=$id AND hero_id=$hero
                        """, ("$id",id), ("$hero",request.HeroId));
                }
                return new(request.Revision+1,request.Slot,request.HeroId);
            });
}
