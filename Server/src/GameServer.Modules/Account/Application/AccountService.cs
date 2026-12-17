using System.Text.RegularExpressions;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Account;

public interface IPasswordHashes
{
    string Hash(string username, string password);
    bool Verify(string username, string hash, string password);
}

public sealed class AccountService(SqliteAccountStore db, IPasswordHashes hashes)
{
    private readonly string dummyHash = hashes.Hash("dummy", Guid.NewGuid().ToString("N"));

    public PlayerView Register(Credentials input, bool initializePrototypeLineup)
    {
        string username = Username(input);
        string password = Password(input);
        return db.CreatePlayer(username, hashes.Hash(username, password), initializePrototypeLineup);
    }

    public string? Authenticate(string token) => db.Authenticate(token);
    public void Revoke(string token) => db.Revoke(token);

    public SessionView Login(Credentials input) => db.CreateSession(Verify(input));
    public DeviceSession Remember(Credentials input) => db.IssueSession(Verify(input), true);
    public DeviceSession Resume(string device) => db.ResumeDevice(device);
    public void Forget(string device) => db.ForgetDevice(device);

    private PlayerView Verify(Credentials input)
    {
        string username = Username(input);
        string password = Password(input);
        var account = db.FindByUsername(username);
        var verified = hashes.Verify(username, account?.PasswordHash ?? dummyHash, password);
        if (account == null || !verified)
            throw new GameFault(401, "invalid-credentials");
        return account.Player;
    }

    static string Username(Credentials input)
    {
        string username = input.Username?.Trim() ?? "";
        if (!Regex.IsMatch(username, @"\A[A-Za-z0-9_]{3,24}\z", RegexOptions.CultureInvariant))
            throw new GameFault(400, "invalid-username");
        return username.ToLowerInvariant();
    }

    static string Password(Credentials input)
    {
        if (input.Password is not { Length: >= 10 and <= 128 } password)
            throw new GameFault(400, "invalid-password-length");
        return password;
    }
}
