using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Character;

public sealed class CharacterRename(SqliteCharacterRepository repository, ProfilePolicyCatalog catalog)
{
    public LocalProfile Apply(string accountId, string? newName, long revision)
    {
        if (revision < 1) throw new GameFault(400, "invalid_revision");
        var name = CharacterName.Validate(newName);
        var policy = catalog.ReadRenameSchedule() ?? throw new GameFault(503, "rename_policy_unavailable");
        return repository.Rename(accountId, name, revision, policy.Revision, policy.CostFor);
    }
}
