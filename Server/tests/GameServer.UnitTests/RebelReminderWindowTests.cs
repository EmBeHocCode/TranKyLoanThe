using System.Text.Json;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.UnitTests;

public sealed class RebelReminderWindowTests
{
    // Node 53 opens at level 40 in the baseline. Injected gate rows only,
    // without a player account, activity grant or server-side discount.
    private static readonly LevelUnlockSchedule Gates = new("test", [(52, 33), (53, 40)]);
    private static readonly long Midnight =
        new DateTimeOffset(2026, 12, 17, 0, 0, 0, TimeSpan.FromHours(8)).ToUnixTimeSeconds();
    private static LocalProfile Profile() => new(1, "fixture", 2, Midnight, 1, 1, 0, 40, 0, 0, 0, 0)
        {LevelUnlocks = Gates.ForLevel(40), ExecutionServerTime = Midnight};

    [Fact]
    public void SerializedProfileOmitsReminderForIncompleteOrStaleState()
    {
        var profile = Profile();
        foreach (var source in new[]
        {
            profile with { ExecutionServerTime = null },
            profile with { ExecutionServerTime = 0 },
            profile with { ExecutionServerTime = long.MaxValue },
            profile with { LevelUnlocks = null },
            profile with { LevelUnlocks = new("", 40, [53]) },
            profile with { LevelUnlocks = new("test", 40, [52]) },
            profile with { Level = 39 }
        })
        {
            var json = JsonSerializer.SerializeToElement(source, JsonSerializerOptions.Web);
            Assert.False(json.TryGetProperty("rebelReminder", out _));
        }
    }

    [Theory]
    [InlineData(0, true, 0, 7200)]
    [InlineData(7200, false, 43200, 43200)]
    [InlineData(75000, false, 86400, 86400)]
    public void ProfileUsesServerTimeForTheCurrentOrUpcomingWindow(int second, bool active, int start, int next)
    {
        var profile = Profile() with { ExecutionServerTime = Midnight + second };
        var json = JsonSerializer.SerializeToElement(profile, JsonSerializerOptions.Web);
        Assert.Equal(Midnight + second, json.GetProperty("execution_server_time").GetInt64());
        var reminder = json.GetProperty("rebelReminder");
        Assert.Equal(4, reminder.EnumerateObject().Count());
        Assert.Equal(active, reminder.GetProperty("active").GetBoolean());
        Assert.Equal(Midnight + start, reminder.GetProperty("startsAt").GetInt64());
        Assert.Equal(Midnight + start + 7200, reminder.GetProperty("endsAt").GetInt64());
        Assert.Equal(Midnight + next, reminder.GetProperty("nextTransitionAt").GetInt64());
    }

    [Fact]
    public void MissingClockOrClosedNodeDoesNotSuggestAnActivity()
    {
        Assert.Null(RebelReminderWindow.For(null, Midnight));
        Assert.Null(RebelReminderWindow.For(Gates.ForLevel(39), Midnight));
        Assert.Null(RebelReminderWindow.For(Gates.ForLevel(40), 0));
        Assert.Null(RebelReminderWindow.For(new("test", 100, [52]), Midnight));
    }

    [Fact]
    public void EntireGameDayFollowsServerClockAndRollsOverAtUtcPlusEight()
    {
        var opened = Gates.ForLevel(40);
        for (var second = 0; second < 86400; second++)
        {
            var now = Midnight + second;
            var window = Assert.IsType<RebelReminderWindow>(RebelReminderWindow.For(opened, now));
            var (start, active) = second switch
            {
                < 7200 => (0, true),
                < 43200 => (43200, false),
                < 50400 => (43200, true),
                < 64800 => (64800, false),
                < 72000 => (64800, true),
                _ => (86400, false)
            };
            Assert.Equal(Midnight + start, window.StartsAt);
            Assert.Equal(Midnight + start + 7200, window.EndsAt);
            Assert.Equal(active, window.Active);
            Assert.Equal(Midnight + start + (active ? 7200 : 0), window.NextTransitionAt);
        }
        Assert.Equal(new RebelReminderWindow(Midnight + 86400, Midnight + 93600, true),
            RebelReminderWindow.For(opened, Midnight + 86400));
    }
}
