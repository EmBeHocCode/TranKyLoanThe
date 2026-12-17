using Microsoft.Data.Sqlite;
using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record FormationState(long Revision, int Level, IReadOnlyDictionary<int,long> HeroesBySlot);

public sealed partial class SqliteCharacterRepository
{
    public (LocalProfile Profile, RosterView Roster) ReadFormationSnapshot(string accountId)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: recovery?.Enabled!=true);
        var profile = (recovery is { Enabled:true }
            ? recovery.ReadProfile(db,tx,accountId,clock??TimeProvider.System)
            : Read(db,tx,accountId)) ?? throw new GameFault(404,"missing_character");
        var snapshot=(profile,ReadRoster(db,tx,accountId));
        tx.Commit();
        return snapshot;
    }

    internal static (LocalProfile Profile,RosterView Roster) ReadFormationSnapshot(
        SqliteConnection db,SqliteTransaction tx,string accountId)
    {
        var profile = Read(db, tx, accountId) ?? throw new GameFault(404, "missing_character");
        var roster = ReadRoster(db, tx, accountId);
        return (profile, roster);
    }

    public FormationState ReadMainFormation(string accountId)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: true);
        var profile = Read(db, tx, accountId) ?? throw new GameFault(404, "missing_character");
        var board=ReadBoard(db,tx,profile);
        tx.Commit();
        return board;
    }

    private static FormationState ReadBoard(SqliteConnection db, SqliteTransaction tx, LocalProfile profile)
    {
        using var query = Command(db,tx,"""
            SELECT slot,hero_instance_id FROM formation_slots WHERE character_id=$id AND mode='main'
            """, ("$id",profile.Uid));
        var placements = new Dictionary<int,long>();
        using (var rows=query.ExecuteReader())
            while (rows.Read()) placements.Add(rows.GetInt32(0),rows.GetInt64(1));
        return new FormationState(profile.Revision,profile.Level,placements);
    }

    // Legacy placement messages have no UUID. One owner revision can commit
    // at most one command. A matching destination alone cannot identify a retry.
    private static FormationState FinishBoard(SqliteConnection db, SqliteTransaction tx, LocalProfile profile,
        long requested, string operation, string fingerprint, string config, bool replay)
    {
        var key=FormattableString.Invariant($"formation-{requested}");
        if (replay)
        {
            using var query=Command(db,tx,"""
                SELECT config_revision FROM asset_receipts
                WHERE character_id=$id AND request_id=$key AND operation=$kind AND fingerprint=$body
                """,("$id",profile.Uid),("$key",key),("$kind",operation),("$body",fingerprint));
            if (profile.Revision-1!=requested || query.ExecuteScalar() is not string recorded)
                throw new GameFault(409,"stale_profile");
            if (recorded!=config) throw new GameFault(409,"catalog_changed");
        }
        else
        {
            profile=profile with { Revision=checked(requested+1) };
            Execute(db,tx,"""
                UPDATE characters SET revision=revision+1 WHERE id=$id;
                INSERT INTO asset_receipts(character_id,request_id,fingerprint,operation,config_revision,result_json,created_at)
                VALUES($id,$key,$body,$kind,$config,$result,$now);
                """,("$id",profile.Uid),("$key",key),("$kind",operation),("$body",fingerprint),
                ("$config",config),("$result",JsonSerializer.Serialize(new { revision=profile.Revision })),
                ("$now",DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        }
        var board=ReadBoard(db,tx,profile);
        tx.Commit();
        return board;
    }

    public FormationState PlaceOwnedHero(string accountId, int slot, int minimumLevel, long heroId, long revision,
        long? expectedHeroId, string config)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: false);
        var profile = Read(db,tx,accountId) ?? throw new GameFault(404,"missing_character");
        if (profile.Level < minimumLevel) throw new GameFault(409,"slot_locked");

        using var actor = Command(db,tx,"""
            SELECT prototype_id FROM hero_instances WHERE id=$hero AND character_id=$id AND is_main=0
            """, ("$hero",heroId), ("$id",profile.Uid));
        if (actor.ExecuteScalar() is not long prototype) throw new GameFault(404,"hero_unavailable");

        using var target = Command(db,tx,"""
            SELECT hero_instance_id FROM formation_slots WHERE character_id=$id AND mode='main' AND slot=$slot
            """, ("$slot",slot), ("$id",profile.Uid));
        var occupant = target.ExecuteScalar() as long?;
        string body=JsonSerializer.Serialize(new { slot, heroId, expectedHeroId });
        if (occupant == heroId && profile.Revision-1==revision)
            return FinishBoard(db,tx,profile,revision,"formation-place",body,config,replay:true);
        if (occupant == heroId && expectedHeroId is null && profile.Revision==revision)
        {
            var board=ReadBoard(db,tx,profile);
            tx.Commit();
            return board;
        }

        if (revision != profile.Revision) throw new GameFault(409,"stale_profile");
        if (occupant != expectedHeroId)
            throw new GameFault(409, expectedHeroId is null ? "slot_occupied" : "formation_changed");
        if (expectedHeroId is not null)
        {
            using var displaced = Command(db, tx, """
                SELECT 1 FROM hero_instances WHERE id=$hero AND character_id=$id AND is_main=0
                """, ("$hero", expectedHeroId.Value), ("$id", profile.Uid));
            if (displaced.ExecuteScalar() is null) throw new GameFault(409, "formation_changed");
            RebindGear(db,tx,profile.Uid,expectedHeroId.Value,heroId,swap:false);
            Execute(db,tx,"DELETE FROM formation_slots WHERE character_id=$id AND mode='battle' AND hero_instance_id=$old",
                ("$id",profile.Uid),("$old",expectedHeroId.Value));
        }
        using var duplicate = Command(db,tx,"""
            SELECT 1 FROM formation_slots f
            JOIN hero_instances h ON h.character_id=f.character_id AND h.id=f.hero_instance_id
            WHERE f.character_id=$id AND f.mode='main' AND f.slot<>$slot AND h.prototype_id=$prototype LIMIT 1
            """, ("$id",profile.Uid), ("$slot",slot), ("$prototype",prototype));
        if (duplicate.ExecuteScalar() is not null) throw new GameFault(409,"formation_duplicate_prototype");

        Execute(db,tx,"""
            INSERT INTO formation_slots VALUES($id,'main',$slot,$hero)
            ON CONFLICT(character_id,mode,slot) DO UPDATE SET hero_instance_id=excluded.hero_instance_id;
            """, ("$id",profile.Uid), ("$slot",slot), ("$hero",heroId));
        return FinishBoard(db,tx,profile,revision,"formation-place",body,config,replay:false);
    }

    public FormationState SwapOwnedHeroes(string accountId, SwapFormationHeroes request, int minimumLevel, string config)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: false);
        var profile = Read(db, tx, accountId) ?? throw new GameFault(404, "missing_character");
        if (profile.Level < minimumLevel) throw new GameFault(409, "slot_locked");

        long? first = ReadSlot(request.FirstSlot);
        long? second = ReadSlot(request.SecondSlot);
        string body=JsonSerializer.Serialize(new { request.FirstSlot, request.SecondSlot, request.FirstHeroId, request.SecondHeroId });
        if (profile.Revision - 1 == request.Revision &&
            first == request.SecondHeroId && second == request.FirstHeroId)
            return FinishBoard(db,tx,profile,request.Revision,"formation-swap",body,config,replay:true);
        if (profile.Revision != request.Revision) throw new GameFault(409, "stale_profile");
        if (first is null || second is null) throw new GameFault(409, "slot_empty");
        if (first != request.FirstHeroId || second != request.SecondHeroId)
            throw new GameFault(409, "formation_changed");

        RebindGear(db,tx,profile.Uid,first.Value,second.Value,swap:true);
        Execute(db, tx, """
            DELETE FROM formation_slots WHERE character_id=$id AND mode='main' AND slot IN ($first,$second);
            INSERT INTO formation_slots VALUES($id,'main',$first,$secondHero),($id,'main',$second,$firstHero);
            """, ("$id", profile.Uid), ("$first", request.FirstSlot), ("$second", request.SecondSlot),
            ("$firstHero", request.FirstHeroId), ("$secondHero", request.SecondHeroId));
        return FinishBoard(db,tx,profile,request.Revision,"formation-swap",body,config,replay:false);

        long? ReadSlot(int slot)
        {
            using var query = Command(db, tx, """
                SELECT hero_instance_id FROM formation_slots WHERE character_id=$id AND mode='main' AND slot=$slot
                """, ("$id", profile.Uid), ("$slot", slot));
            return query.ExecuteScalar() as long?;
        }
    }

    // HeroInfo.getArmInfo resolves through HeroFormationData.arming[formationPos].
    // The ordinary gear stays on the formation slot when its occupant changes.
    private static void RebindGear(Microsoft.Data.Sqlite.SqliteConnection db, Microsoft.Data.Sqlite.SqliteTransaction tx,
        long owner, long first, long second, bool swap)
    {
        var gear = new List<(long Id, long Hero, int Type)>();
        using (var query = Command(db,tx,"""
            SELECT id,hero_id,position FROM equipment_instances
            WHERE character_id=$owner AND hero_id IN ($first,$second)
            """, ("$owner",owner), ("$first",first), ("$second",second)))
        using (var rows = query.ExecuteReader())
            while (rows.Read())
            {
                var hero = rows.GetInt64(1);
                if (rows.GetInt32(2)>4 || (!swap && hero==second)) throw new GameFault(409,"unequip_required");
                gear.Add((rows.GetInt64(0),hero==first ? second : first,rows.GetInt32(2)));
            }
        if (gear.Count==0) return;
        // Release both sets before rebinding to avoid a transient unique key collision.
        Execute(db,tx,"""
            UPDATE equipment_instances SET hero_id=NULL,position=NULL
            WHERE character_id=$owner AND hero_id IN ($first,$second)
            """, ("$owner",owner), ("$first",first), ("$second",second));
        foreach (var entry in gear)
            Execute(db,tx,"""
                UPDATE equipment_instances SET hero_id=$hero,position=$type,revision=revision+1
                WHERE character_id=$owner AND id=$item
                """, ("$owner",owner), ("$hero",entry.Hero), ("$type",entry.Type), ("$item",entry.Id));
    }
}
