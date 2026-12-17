using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed class SqliteAccountStore(string databasePath)
{
    private const string PlayerFields = "id,username,coins,lineup,COALESCE(display_name,username),level,stamina,stamina_limit,gold";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly SqliteDatabase database = new(databasePath);

    public void Initialize() => AccountMigration.Apply(database, databasePath);

    public PlayerView CreatePlayer(string username, string passwordHash, bool initializePrototypeLineup = true)
    {
        string id = Guid.NewGuid().ToString("N");
        string[] lineup = initializePrototypeLineup ? Roster.Heroes.Select(hero => hero.Id).ToArray() : [];
        using var db = database.Open();
        using var insert = Command(db, null,
            "INSERT INTO players(id,username,password_hash,lineup,created_at) VALUES($id,$name,$pass,$lineup,$time)",
            ("$id", id), ("$name", username), ("$pass", passwordHash), ("$lineup", Encode(lineup)), ("$time", Now));
        try { insert.ExecuteNonQuery(); }
        catch (SqliteException exception) when (exception.SqliteExtendedErrorCode == 2067)
        {
            throw new GameFault(409, "username-taken");
        }
        return GetPlayer(db, null, id);
    }

    public StoredAccount? FindByUsername(string username)
    {
        using var db = database.Open();
        using var query = Command(db, null,
            $"SELECT {PlayerFields},password_hash FROM players WHERE username=$name", ("$name", username));
        using var reader = query.ExecuteReader();
        return reader.Read() ? new StoredAccount(ReadPlayer(reader), reader.GetString(reader.GetOrdinal("password_hash"))) : null;
    }

    public SessionView CreateSession(PlayerView player)
    {
        var session=IssueSession(player, false);
        return new SessionView(session.Token,session.ExpiresAt,player);
    }

    public DeviceSession IssueSession(PlayerView player, bool remember)
    {
        string token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        string? device = remember ? Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) : null;
        var expiry = DateTimeOffset.UtcNow.AddHours(12);
        using var db = database.Open();
        using var transaction = db.BeginTransaction(deferred: false);
        using (var prune = Command(db, transaction, "DELETE FROM sessions WHERE expires_at<=$now AND device_hash IS NULL", ("$now", Now)))
            prune.ExecuteNonQuery();
        using (var insert = Command(db, transaction,
                   "INSERT INTO sessions(token_hash,player_id,expires_at,device_hash) VALUES($hash,$id,$expiry,$device)",
                   ("$device", device is null ? null : TokenHash(device)),
                   ("$hash", TokenHash(token)), ("$id", player.Id), ("$expiry", expiry.ToUnixTimeSeconds())))
            insert.ExecuteNonQuery();
        transaction.Commit();
        return new DeviceSession(token, expiry, device);
    }

    // The device credential is never accepted as gameplay authorization.
    // A lost response can be retried, replacing only this device's access token.
    public DeviceSession ResumeDevice(string device)
    {
        string token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var expiry = DateTimeOffset.UtcNow.AddHours(12);
        using var db=database.Open();
        using var update=Command(db,null,"""
            UPDATE sessions SET token_hash=$access,expires_at=$expiry WHERE device_hash=$device
            """,("$access",TokenHash(token)),("$expiry",expiry.ToUnixTimeSeconds()),("$device",TokenHash(device)));
        if (update.ExecuteNonQuery()!=1) throw new GameFault(401,"invalid_session");
        return new DeviceSession(token,expiry,null);
    }

    public void ForgetDevice(string device)
    {
        using var db=database.Open();
        using var delete=Command(db,null,"DELETE FROM sessions WHERE device_hash=$device",("$device",TokenHash(device)));
        delete.ExecuteNonQuery();
    }

    public string? Authenticate(string token)
    {
        using var db = database.Open();
        using var query = Command(db, null,
            "SELECT player_id FROM sessions WHERE token_hash=$hash AND expires_at>$now",
            ("$hash", TokenHash(token)), ("$now", Now));
        return query.ExecuteScalar() as string;
    }

    public void Revoke(string token)
    {
        using var db = database.Open();
        using var command = Command(db, null, "DELETE FROM sessions WHERE token_hash=$hash", ("$hash", TokenHash(token)));
        command.ExecuteNonQuery();
    }

    public PlayerView GetPlayer(string id)
    {
        using var db = database.Open();
        return GetPlayer(db, null, id);
    }

    public PlayerView RenamePlayer(string id, string displayName)
    {
        using var db = database.Open();
        using var transaction = db.BeginTransaction(deferred: false);
        using (var update = Command(db, transaction, "UPDATE players SET display_name=$name WHERE id=$id",
                   ("$name", displayName), ("$id", id)))
            update.ExecuteNonQuery();
        var player = GetPlayer(db, transaction, id);
        transaction.Commit();
        return player;
    }

    public PlayerView SetLineup(string id, string[] lineup)
    {
        using var db = database.Open();
        using var transaction = db.BeginTransaction(deferred: false);
        using (var update = Command(db, transaction, "UPDATE players SET lineup=$lineup WHERE id=$id",
                   ("$lineup", Encode(lineup)), ("$id", id)))
            update.ExecuteNonQuery();
        var result = GetPlayer(db, transaction, id);
        transaction.Commit();
        return result;
    }

    internal static PlayerView GetPlayer(SqliteConnection db, SqliteTransaction? transaction, string id)
    {
        using var query = Command(db, transaction, $"SELECT {PlayerFields} FROM players WHERE id=$id", ("$id", id));
        using var reader = query.ExecuteReader();
        return reader.Read() ? ReadPlayer(reader) : throw new GameFault(404, "player-missing");
    }

    private static PlayerView ReadPlayer(SqliteDataReader reader)
    {
        return new PlayerView(reader.GetString(0), reader.GetString(1), reader.GetInt32(2),
            Decode<string[]>(reader.GetString(3)), reader.GetString(4), reader.GetInt32(5),
            reader.GetInt32(6), reader.GetInt32(7), reader.GetInt32(8));
    }

    private static string Encode<T>(T value) => JsonSerializer.Serialize(value, Json);
    private static T Decode<T>(string value) => JsonSerializer.Deserialize<T>(value, Json)
        ?? throw new InvalidOperationException("Missing stored JSON.");
    private static string TokenHash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}
