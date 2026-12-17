namespace TranKyLoanThe.GameServer.Modules.Missions;

// Baseline 1.4.4199. These projections select config values only. A tier does
// not imply enough points, an unclaimed chest or an awardable reward type.
public static class DailyMissionRewards
{
    // DayTaskPointReader.getInfoById uses DayTaskData's level at refresh.
    // Return the one-based suffix of rewardN, including an empty rewardN.
    // Below the first threshold Lua returns an empty list without a tier.
    public static int? PointRewardTier(int refreshLevel, ReadOnlySpan<int> levelRange)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(refreshLevel, 1);
        var tier = 0;
        while (tier < levelRange.Length && refreshLevel >= levelRange[tier]) tier++;
        return tier == 0 ? null : tier;
    }

    // TaskDto.getExpRewardByLevel and TaskProxy.quickFetch use the current
    // player level. Both coefficients default independently to zero in Lua.
    public static long Experience(int currentLevel, ReadOnlySpan<long> expReward)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(currentLevel, 1);
        var initial = expReward.Length > 0 ? expReward[0] : 0;
        var perLevel = expReward.Length > 1 ? expReward[1] : 0;
        return checked(initial + currentLevel * perLevel);
    }
}
