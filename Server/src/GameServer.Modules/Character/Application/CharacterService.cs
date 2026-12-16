using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Character;

public sealed class CharacterService(SqliteCharacterRepository repository, ConfigCatalog catalog, AssetCatalog? assets=null)
{
    public LocalProfile? Read(string accountId) => repository.Read(accountId);

    public LocalProfile SetHeadFrame(string accountId, ChangeHeadFrame change)
    {
        if (change.FrameId is null or < 0) throw new GameFault(400, "invalid_frame");
        if (change.Revision < 1) throw new GameFault(400, "invalid_revision");
        return repository.SetHeadFrame(accountId, change.FrameId.Value, change.Revision);
    }

    public LocalProfile Create(string accountId, int templateId, string? displayName)
    {
        string name = CharacterName.Validate(displayName);
        if (!catalog.HasStarterTemplate(templateId))
            throw new GameFault(400, "invalid_template");
        return repository.Create(accountId, templateId, name, assets?.Bags(),assets?.Campaign()?.Revision);
    }
}
