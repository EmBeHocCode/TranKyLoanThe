using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed partial class SqliteCharacterRepository(SqliteDatabase database,TimeProvider? clock=null,
    SqliteExecutionClock? recovery=null)
{
    // Mutations check their original revision before any time-based credit.
    // Include the persisted timer without changing the mutation receipt.
    private LocalProfile? Snapshot(SqliteConnection db,SqliteTransaction tx,string accountId)
    {
        var profile=Read(db,tx,accountId);
        return profile!=null && recovery is { Enabled:true }
            ? recovery.WithClock(db,tx,profile,clock??TimeProvider.System) : profile;
    }

    public LocalProfile? Read(string accountId)
    {
        using var db = database.Open();
        return Read(db, null, accountId);
    }

    public LocalProfile Create(string accountId, int templateId, string name, BagPolicy? bags = null,
        string? campaignRevision=null)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: false);
        var current = Snapshot(db,tx,accountId);
        if (current != null)
        {
            if (current.TemplateId != templateId || current.Name != name)
                throw new GameFault(409, "already_created");
            tx.Commit();
            return current;
        }

        var now=(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds();
        using var insert = Command(db, tx, """
            INSERT INTO characters(account_id,name,name_key,template_id,created_at,guide_id,level,exp)
            VALUES($account,$name,$key,$template,$now,10601,1,0) RETURNING id;
            """, ("$account", accountId), ("$name", name), ("$key", name.ToUpperInvariant()),
            ("$template", templateId), ("$now", now));
        long id;
        try
        {
            id = (long)insert.ExecuteScalar()!;
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 2067)
        {
            throw new GameFault(409, "name_used");
        }

        Execute(db, tx, SqliteAssetRepository.InsertHeroSql,
            ("$id",id),("$tid",templateId),("$proto",templateId),("$main",1));
        // Migration keeps the same initial values established by the Dev 06 profile.
        Execute(db, tx, """
            INSERT INTO wallet_balances VALUES($id,'execution',100),($id,'copper',0),($id,'gold',0);
            INSERT INTO campaign_state(character_id,claimed_milestones) VALUES($id,0);
            """, ("$id", id));

        if (campaignRevision!=null)
            Execute(db,tx,"""
                UPDATE campaign_state SET catalog_revision=$r WHERE character_id=$id;
                INSERT INTO campaign_chapters VALUES($id,1000,0),($id,1001,0),($id,2001,0);
                INSERT INTO campaign_daily_windows VALUES($id,$until);
                """,("$id",id),("$r",campaignRevision),("$until",GameCalendar.Boundary(now)));
        if (bags!=null) SqliteAssetRepository.SeedBags(db,tx,bags,id);
        var created = (recovery is { Enabled:true }
            ? recovery.ReadProfile(db,tx,accountId,clock??TimeProvider.System)
            : Read(db, tx, accountId)) ?? throw new InvalidOperationException("Created character was not found.");
        tx.Commit();
        return created;
    }

    public LocalProfile SetHeadFrame(string accountId, int frameId, long revision)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: false);
        var current = Snapshot(db,tx,accountId) ?? throw new GameFault(404, "missing_character");
        if (current.Revision != revision && !(current.HeadFrame == frameId && current.Revision - 1 == revision))
            throw new GameFault(409, "stale_profile");
        if (frameId != 0 && !current.OwnedFrames.Contains(frameId))
            throw new GameFault(409, "frame_unavailable");
        if (frameId != current.HeadFrame)
        {
            Execute(db, tx, """
                UPDATE character_head_frames SET equipped=0 WHERE character_id=$id AND equipped=1;
                UPDATE character_head_frames SET equipped=1 WHERE character_id=$id AND frame_id=$frame;
                UPDATE characters SET revision=revision+1 WHERE id=$id;
                """, ("$id", current.Uid), ("$frame", frameId));
            current = current with { HeadFrame = frameId, Revision = current.Revision + 1 };
        }
        tx.Commit();
        return current;
    }

    public LocalProfile SetFormation(string accountId, int slot, long revision, long? heroId = null)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: false);
        var current = Snapshot(db,tx,accountId) ?? throw new GameFault(404, "missing_character");
        using var ownHero = Command(db, tx, "SELECT id FROM hero_instances WHERE character_id=$id AND is_main=1",
            ("$id", current.Uid));
        long ownedStarter = (long)ownHero.ExecuteScalar()!;
        if (heroId.HasValue && heroId != ownedStarter)
            throw new GameFault(404, "hero_unavailable");

        if (revision > current.Revision || (revision != current.Revision && current.FormationSlot != slot))
            throw new GameFault(409, "stale_profile");
        if (current.FormationSlot != slot)
        {
            Execute(db, tx, """
                INSERT INTO formation_slots VALUES($id,'main',$slot,$hero);
                UPDATE characters SET revision=revision+1 WHERE id=$id;
                """, ("$id", current.Uid), ("$slot", slot), ("$hero", ownedStarter));
            current = current with { FormationSlot = slot, Revision = current.Revision + 1 };
        }

        tx.Commit();
        return current;
    }

    public RosterView ReadRoster(string accountId)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: true);
        var roster = ReadRoster(db, tx, accountId);
        tx.Commit();
        return roster;
    }

    private static RosterView ReadRoster(SqliteConnection db, SqliteTransaction? tx, string accountId)
    {
        using var query = Command(db, tx, """
            SELECT h.id,h.template_id,h.level,h.is_main,f.slot,h.prototype_id,h.evolve_step,b.capacity,h.star,c.revision,p.slot FROM characters c
            JOIN hero_instances h ON h.character_id=c.id
            LEFT JOIN character_bag_limits b ON b.character_id=c.id AND b.bag='hero'
            LEFT JOIN formation_slots f ON f.character_id=c.id AND f.hero_instance_id=h.id AND f.mode='main'
            LEFT JOIN formation_slots p ON p.character_id=c.id AND p.hero_instance_id=h.id AND p.mode='battle'
            WHERE c.account_id=$account ORDER BY h.is_main DESC,h.id
            """, ("$account", accountId));
        using var rows = query.ExecuteReader();
        var heroes = new List<HeroEntry>();
        int? capacity=null;
        while (rows.Read())
        {
            if (!rows.IsDBNull(7)) capacity ??= rows.GetInt32(7);
            heroes.Add(new HeroEntry(rows.GetInt64(0), rows.GetInt32(1), rows.GetInt32(2),
                rows.GetBoolean(3), rows.IsDBNull(4) ? null : rows.GetInt32(4))
                { PrototypeId = rows.GetInt32(5), EvolveStep = rows.GetInt32(6), Star = rows.GetInt32(8),
                    OwnerRevision = rows.GetInt64(9), BattlePosition=rows.IsDBNull(10) ? null : rows.GetInt32(10) });
        }
        rows.Close();
        var byId = heroes.ToDictionary(h => h.Id);
        using var gear = Command(db, tx, """
            SELECT e.hero_id,e.template_id,e.position,e.level,COALESCE(r.progress_level,0) FROM equipment_instances e
            LEFT JOIN equipment_refinement r ON r.equipment_id=e.id
            JOIN characters c ON c.id=e.character_id
            WHERE c.account_id=$account AND e.hero_id IS NOT NULL ORDER BY e.hero_id,e.position
            """, ("$account", accountId));
        using var items = gear.ExecuteReader();
        while (items.Read())
            byId[items.GetInt64(0)].Arms.Add(new(items.GetInt32(1),items.GetInt32(2),
                items.IsDBNull(3) ? null : items.GetInt32(3),items.GetInt32(4)));
        return new RosterView(heroes) { HeroCapacity=capacity };
    }

    internal static LocalProfile? Read(SqliteConnection db, SqliteTransaction? tx, string accountId)
    {
        using var query = Command(db, tx, """
            SELECT c.id,c.name,c.template_id,c.created_at,f.slot,c.revision,c.guide_id,c.level,c.exp,
                (SELECT balance FROM wallet_balances WHERE character_id=c.id AND currency_id='execution'),
                (SELECT balance FROM wallet_balances WHERE character_id=c.id AND currency_id='copper'),
                (SELECT balance FROM wallet_balances WHERE character_id=c.id AND currency_id='gold'),c.rename_count,
                COALESCE((SELECT frame_id FROM character_head_frames WHERE character_id=c.id AND equipped=1),0),
                (SELECT group_concat(frame_id) FROM
                    (SELECT frame_id FROM character_head_frames WHERE character_id=c.id ORDER BY frame_id)),
                (SELECT json_group_array(json_object('Slot',slot,'TemplateId',template_id)) FROM
                    (SELECT s.slot,t.template_id FROM formation_slots s
                     JOIN hero_instances t ON t.character_id=s.character_id AND t.id=s.hero_instance_id
                     WHERE s.character_id=c.id AND s.mode='main' AND s.slot BETWEEN 2 AND 6 AND t.is_main=0
                     ORDER BY s.slot)),
                (SELECT json_group_array(json_array(w.fashion_id,w.level,w.expires_at,w.equipped_visual,
                        w.equipped_attribute,w.catalog_revision,w.acquired_at,b.book_id,b.slot_id))
                    FROM wardrobe_grants w LEFT JOIN bright_book_slots b
                      USING(character_id,fashion_id,source_kind,source_key,period_key)
                    WHERE w.character_id=c.id)
            FROM characters c
            LEFT JOIN hero_instances h ON h.character_id=c.id AND h.is_main=1
            LEFT JOIN formation_slots f ON f.character_id=c.id AND f.hero_instance_id=h.id AND f.mode='main'
            WHERE c.account_id=$id;
            """, ("$id", accountId));
        using var row = query.ExecuteReader();
        return row.Read() ? new LocalProfile(row.GetInt64(0), row.GetString(1), row.GetInt32(2),
            row.GetInt64(3), row.IsDBNull(4) ? null : row.GetInt32(4), row.GetInt64(5), row.GetInt32(6),
            row.GetInt32(7), row.GetInt64(8), row.GetInt64(9), row.GetInt64(10), row.GetInt64(11))
            {
                FashionRights = ReadRights(row.GetString(16)),
                RenameCount = row.GetInt32(12),
                HeadFrame = row.GetInt32(13),
                TownHeroes = row.GetString(15) == "[]" ? Array.Empty<TownHero>() :
                    System.Text.Json.JsonSerializer.Deserialize<TownHero[]>(row.GetString(15))!,
                OwnedFrames = row.IsDBNull(14) ? Array.Empty<int>() : Array.ConvertAll(row.GetString(14).Split(','), int.Parse)
            } : null;
    }
}
