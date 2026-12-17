using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Economy;

public sealed class ExecutionRecovery(SqliteExecutionClock store,TimeProvider clock)
{
    public LocalProfile? Read(string account) => store.Read(account,clock);

    public LocalProfile Recover(string account)
    {
        if (!store.Enabled) throw new GameFault(409,"execution_unavailable");
        return Read(account) ?? throw new GameFault(404,"missing_character");
    }
}
