using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Hero;

public sealed class HeroRoster(SqliteCharacterRepository repository, HeroAttributes? attributes=null)
{
    public RosterView Read(string accountId)
    {
        var roster=repository.ReadRoster(accountId);
        return attributes?.Apply(roster) ?? roster;
    }
}
