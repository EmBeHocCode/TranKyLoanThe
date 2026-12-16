namespace TranKyLoanThe.GameServer.Protocol;

// Config.startSecondPerDay=0, TimeManager.getNextRefreshTime, UTC+8.
// A short delay on the client notification does not extend the billing day.
public static class GameCalendar
{
    private const int Offset=8*3600;
    private const int Day=24*3600;
    public static long GameDay(long seconds)=>checked(seconds+Offset)/Day;
    public static long Boundary(long seconds,int days=1)=>checked((GameDay(seconds)+days)*Day-Offset);
}
