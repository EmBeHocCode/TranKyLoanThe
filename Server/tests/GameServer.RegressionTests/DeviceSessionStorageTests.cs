using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public class DeviceSessionStorageTests
{
    [Fact]
    public void ExpiredAccessCanBeRenewedAfterRestartButRevokedDevicesCannot()
    {
        var root=Environment.GetEnvironmentVariable("TRANKY_TEST_ARTIFACTS") ?? Path.GetTempPath();
        var path=Path.Combine(root,$"device-{Guid.NewGuid():N}.sqlite3");
        var store=new SqliteAccountStore(path);
        store.Initialize();
        var player=store.CreatePlayer("device_fixture","fixture-hash",false);
        var remembered=store.IssueSession(player,true);
        Assert.NotNull(remembered.DeviceToken);
        var ordinary=store.CreateSession(player);
        using (var db=new SqliteDatabase(path).Open())
        using (var tx=db.BeginTransaction())
        {
            using var check=Command(db,tx,"""
                SELECT COUNT(*) FROM sessions WHERE token_hash IN ($a,$b) OR device_hash IN ($a,$b)
                """,("$a",remembered.Token),("$b",remembered.DeviceToken));
            Assert.Equal(0L,check.ExecuteScalar());
            Execute(db,tx,"UPDATE sessions SET expires_at=1");
            tx.Commit();
        }
        var reopened=new SqliteAccountStore(path);
        reopened.Initialize();
        Assert.Null(reopened.Authenticate(ordinary.Token));
        Assert.Null(reopened.Authenticate(remembered.Token));
        reopened.CreateSession(player); // prune ordinary expired sessions
        var refreshed=reopened.ResumeDevice(remembered.DeviceToken);
        Assert.Equal(player.Id,reopened.Authenticate(refreshed.Token));
        Assert.Null(reopened.Authenticate(remembered.DeviceToken));
        reopened.Revoke(refreshed.Token);
        Assert.Throws<GameFault>(()=>reopened.ResumeDevice(remembered.DeviceToken));
    }
}
