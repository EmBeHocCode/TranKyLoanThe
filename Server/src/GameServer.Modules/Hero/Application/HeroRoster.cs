using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Hero;

public sealed class HeroRoster(SqliteCharacterRepository repository)
{
    public RosterView Read(string accountId) => repository.ReadRoster(accountId);
}
