using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed class SqlitePreviewRooms(SqliteDatabase database)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public RoomView CreateRoom(string hostId)
    {
        using var db = database.Open();
        using var transaction = db.BeginTransaction(deferred: false);
        var host = SqliteAccountStore.GetPlayer(db, transaction, hostId);
        string id = Guid.NewGuid().ToString("N");
        for (int attempt = 0; attempt < 4; attempt++)
        {
            string code = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
            using var insert = Command(db, transaction, """
                INSERT OR IGNORE INTO rooms(id,invite_code,host_id,host_lineup,created_at)
                VALUES($id,$code,$host,$lineup,$time)
                """, ("$id", id), ("$code", code), ("$host", hostId), ("$lineup", Encode(host.Lineup)), ("$time", Now));
            if (insert.ExecuteNonQuery() == 1)
            {
                var room = GetRoom(db, transaction, "id", id);
                transaction.Commit();
                return room;
            }
        }
        throw new GameFault(503, "room-code-unavailable");
    }

    public RoomView JoinRoom(string code, string playerId)
    {
        using var db = database.Open();
        using var transaction = db.BeginTransaction(deferred: false);
        var room = GetRoom(db, transaction, "invite_code", code);
        if (room.GuestId == playerId)
        {
            transaction.Commit();
            return room;
        }
        if (room.HostId == playerId) throw new GameFault(409, "cannot-join-own-room");
        if (room.GuestId != null || room.Replay != null) throw new GameFault(409, "room-full");

        var guest = SqliteAccountStore.GetPlayer(db, transaction, playerId);
        using (var update = Command(db, transaction,
                   "UPDATE rooms SET guest_id=$guest,guest_lineup=$lineup WHERE id=$id",
                   ("$guest", playerId), ("$lineup", Encode(guest.Lineup)), ("$id", room.Id)))
            update.ExecuteNonQuery();
        var result = GetRoom(db, transaction, "id", room.Id);
        transaction.Commit();
        return result;
    }

    public RoomView GetRoom(string id, string playerId)
    {
        using var db = database.Open();
        var room = GetRoom(db, null, "id", id);
        RequireMember(room, playerId);
        return room;
    }

    public RoomView StartRoom(string id, string playerId)
    {
        using var db = database.Open();
        using var transaction = db.BeginTransaction(deferred: false);
        var room = GetRoom(db, transaction, "id", id);
        RequireMember(room, playerId);
        if (room.HostId != playerId) throw new GameFault(403, "host-required");
        if (room.Replay != null)
        {
            transaction.Commit();
            return room;
        }
        if (room.GuestId == null || room.GuestLineup == null) throw new GameFault(409, "waiting-for-guest");

        var replay = BattleEngine.Simulate(room.HostLineup, room.GuestLineup, RandomNumberGenerator.GetInt32(int.MaxValue));
        int hostReward = Reward(replay.Winner, "host");
        int guestReward = Reward(replay.Winner, "guest");
        using (var update = Command(db, transaction, """
                   UPDATE rooms SET replay=$replay,host_reward=$host,guest_reward=$guest,finished_at=$time WHERE id=$id
                   """, ("$replay", Encode(replay)), ("$host", hostReward),
                   ("$guest", guestReward), ("$time", Now), ("$id", id)))
            update.ExecuteNonQuery();
        Grant(db, transaction, id, room.HostId, hostReward);
        Grant(db, transaction, id, room.GuestId, guestReward);
        transaction.Commit();
        return room with { State = "finished", Replay = replay, HostReward = hostReward, GuestReward = guestReward };
    }

    private static int Reward(string winner, string side) => winner == "draw" ? 35 : winner == side ? 60 : 20;

    private static void Grant(SqliteConnection db, SqliteTransaction transaction, string room, string player, int coins)
    {
        using (var insert = Command(db, transaction,
                   "INSERT INTO rewards(room_id,player_id,coins) VALUES($room,$player,$coins)",
                   ("$room", room), ("$player", player), ("$coins", coins)))
            insert.ExecuteNonQuery();
        using var update = Command(db, transaction, "UPDATE players SET coins=coins+$coins WHERE id=$id",
            ("$coins", coins), ("$id", player));
        update.ExecuteNonQuery();
    }

    private static RoomView GetRoom(SqliteConnection db, SqliteTransaction? transaction, string key, string value)
    {
        const string fields = "SELECT id,invite_code,host_id,guest_id,host_lineup,guest_lineup,replay,host_reward,guest_reward FROM rooms";
        string where = key == "id" ? " WHERE id=$key" : " WHERE invite_code=$key";
        using var query = Command(db, transaction, fields + where, ("$key", value));
        using var r = query.ExecuteReader();
        if (!r.Read()) throw new GameFault(404, "room-missing");
        var guest = r.IsDBNull(3) ? null : r.GetString(3);
        var replay = r.IsDBNull(6) ? null : Decode<BattleReplay>(r.GetString(6));
        string state = replay != null ? "finished" : guest == null ? "waiting" : "ready";
        return new RoomView(r.GetString(0), r.GetString(1), state, r.GetString(2), guest,
            Decode<string[]>(r.GetString(4)), r.IsDBNull(5) ? null : Decode<string[]>(r.GetString(5)), replay,
            r.IsDBNull(7) ? null : r.GetInt32(7), r.IsDBNull(8) ? null : r.GetInt32(8));
    }

    private static void RequireMember(RoomView room, string playerId)
    {
        if (room.HostId != playerId && room.GuestId != playerId) throw new GameFault(403, "room-member-required");
    }


    private static string Encode<T>(T value) => JsonSerializer.Serialize(value, Json);
    private static T Decode<T>(string value) => JsonSerializer.Deserialize<T>(value, Json)
        ?? throw new InvalidOperationException("Missing stored JSON.");
    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}
