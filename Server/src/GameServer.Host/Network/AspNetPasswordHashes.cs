using Microsoft.AspNetCore.Identity;
using TranKyLoanThe.GameServer.Modules.Account;

namespace TranKyLoanThe.GameServer.Host;

internal sealed class AspNetPasswordHashes : IPasswordHashes
{
    private readonly PasswordHasher<string> hasher = new();

    public string Hash(string username, string password) => hasher.HashPassword(username, password);

    public bool Verify(string username, string hash, string password) =>
        hasher.VerifyHashedPassword(username, hash, password) != PasswordVerificationResult.Failed;
}
