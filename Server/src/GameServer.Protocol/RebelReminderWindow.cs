namespace TranKyLoanThe.GameServer.Protocol;

// MainMenuProxy.init + MainTipsMoreItem.setRebelTime, baseline 1.4.4199.
// This is a HUD time window. MainMenuBtn also suppresses a visited window in
// its local session. Neither the reminder nor its timing authorizes a purchase.
public sealed record RebelReminderWindow(long StartsAt, long EndsAt, bool Active)
{
    public long NextTransitionAt => Active ? EndsAt : StartsAt;

    public static RebelReminderWindow? For(LevelUnlocks? gates, long serverTime)
    {
        if (gates is null || string.IsNullOrWhiteSpace(gates.Revision) || gates.Open?.Contains(53) != true ||
            serverTime <= 0 || serverTime > DateTimeOffset.MaxValue.ToUnixTimeSeconds()) return null;
        var midnight = GameCalendar.Boundary(serverTime, 0);
        // The first window whose end is still in the future, including
        // tomorrow's midnight window after the last one closes at 20:00.
        ReadOnlySpan<int> starts = [0, 12, 18, 24];
        foreach (var hour in starts)
        {
            var start = checked(midnight + hour * 3600);
            var end = checked(start + 2 * 3600);
            if (serverTime < end) return new(start, end, serverTime >= start);
        }
        throw new InvalidOperationException("No next reminder window for this game day.");
    }
}
