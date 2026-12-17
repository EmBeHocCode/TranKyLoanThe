using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Hero;

public sealed class HeroRoster(SqliteCharacterRepository repository, HeroAttributes? attributes=null, Wardrobe? wardrobe=null)
{
    public RosterView Read(string accountId)
    {
        if (attributes==null) return repository.ReadRoster(accountId);
        var (profile,roster)=repository.ReadFormationSnapshot(accountId);
        return attributes.Apply(roster,wardrobe?.ForClient(profile) ?? profile);
    }
}
