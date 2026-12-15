namespace TranKyLoanThe.GameServer.Core;

public sealed class GameFault(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
