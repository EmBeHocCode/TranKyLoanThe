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
        string token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var expiry = DateTimeOffset.UtcNow.AddHours(12);
        using var db = database.Open();
        using var transaction = db.BeginTransaction(deferred: false);
        using (var prune = Command(db, transaction, "DELETE FROM sessions WHERE expires_at<=$now", ("$now", Now)))
            prune.ExecuteNonQuery();
        using (var insert = Command(db, transaction,
                   "INSERT INTO sessions(token_hash,player_id,expires_at) VALUES($hash,$id,$expiry)",
                   ("$hash", TokenHash(token)), ("$id", player.Id), ("$expiry", expiry.ToUnixTimeSeconds())))
            insert.ExecuteNonQuery();
        transaction.Commit();
        return new SessionView(token, expiry, player);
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
