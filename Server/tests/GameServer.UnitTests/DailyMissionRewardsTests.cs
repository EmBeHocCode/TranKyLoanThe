using TranKyLoanThe.GameServer.Modules.Missions;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.UnitTests;

public sealed class DailyMissionRewardsTests
{
    // Synthetic thresholds, not game data. Expected suffixes were measured
    // with DayTaskPointReader.getInfoById under LuaJIT, including empty reward3.
    [Theory]
    [InlineData(1, null)]
    [InlineData(3, null)]
    [InlineData(4, 1)]
    [InlineData(9, 1)]
    [InlineData(10, 2)]
    [InlineData(15, 2)]
    [InlineData(16, 3)]
    [InlineData(24, 3)]
    [InlineData(25, 4)]
    [InlineData(200, 4)]
    public void LevelAtRefreshSelectsTheLastReachedColumn(int level, int? expected)
    {
        Assert.Equal(expected, DailyMissionRewards.PointRewardTier(level, [4, 10, 16, 25]));
    }

    [Fact]
    public void ChestAndExperienceUseDifferentLevelSnapshotsAfterLevelUp()
    {
        const int refreshLevel = 15, currentLevel = 17;
        Assert.Equal(2, DailyMissionRewards.PointRewardTier(refreshLevel, [4, 10, 16, 25]));
        Assert.Equal(159, DailyMissionRewards.Experience(currentLevel, [40, 7]));
    }

    [Fact]
    public void ConfigOrderAndEmptyRangesArePreserved()
    {
        // The Lua reader breaks on the first higher threshold, without sorting.
        Assert.Equal(1, DailyMissionRewards.PointRewardTier(10, [4, 16, 10]));
        Assert.Equal(3, DailyMissionRewards.PointRewardTier(10, [4, 10, 10]));
        Assert.Null(DailyMissionRewards.PointRewardTier(10, []));
    }

    [Fact]
    public void ExperienceMatchesTaskDtoWithAbsentAndSignedCoefficients()
    {
        Assert.Equal(0, DailyMissionRewards.Experience(17, []));
        Assert.Equal(40, DailyMissionRewards.Experience(17, [40]));
        Assert.Equal(119, DailyMissionRewards.Experience(17, [0, 7]));
        Assert.Equal(33, DailyMissionRewards.Experience(17, [50, -1]));
    }

    [Fact]
    public void RejectsUnknownPlayerLevelsAndOverflowInsteadOfWrapping()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DailyMissionRewards.PointRewardTier(0, [1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => DailyMissionRewards.Experience(0, [40, 7]));
        Assert.Throws<OverflowException>(() => DailyMissionRewards.Experience(2, [0, long.MaxValue]));
        Assert.Throws<OverflowException>(() => DailyMissionRewards.Experience(1, [long.MaxValue, 1]));
    }
}
