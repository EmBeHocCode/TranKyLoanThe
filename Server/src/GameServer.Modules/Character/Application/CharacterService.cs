using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Character;

public sealed class CharacterService(SqliteCharacterRepository repository, ConfigCatalog catalog)
{
    public LocalProfile? Read(string accountId) => repository.Read(accountId);

    public LocalProfile Create(string accountId, int templateId, string? displayName)
    {
        string name = CharacterName.Validate(displayName);
        if (!catalog.HasStarterTemplate(templateId))
            throw new GameFault(400, "invalid_template");
        return repository.Create(accountId, templateId, name);
    }
}
