namespace TranKyLoanThe.GameServer.Protocol;

public sealed record MainFormationSlot(int Slot, int RequiredLevel, bool Unlocked, long? HeroId);
public sealed record FormationSnapshot(LocalProfile Profile, RosterView Roster, MainFormationView Formation,
    string ConfigRevision);
public sealed record MainFormationView(long Revision, IReadOnlyList<MainFormationSlot> Slots)
{
    public bool CanReplace => true;
    public int? DischargeLevel { get; init; }
    public string? ConfigRevision { get; init; }
    public BattleLineup? Lineup { get; init; }
}
public sealed record BattleLineup(string ConfigRevision, BattleCell[] Cells);
public sealed record BattleCell(int Position, int RequiredLevel, string? HeroId);
public sealed record SaveBattleLineup(Guid RequestId, long Revision, string ConfigRevision, long[] Heroes);
public sealed record LineupReceipt(long Revision);
public sealed record PlaceFormationHero(long HeroId, long Revision, long? ExpectedHeroId = null, string? ConfigRevision = null);
public sealed record SwapFormationHeroes(int FirstSlot, int SecondSlot, long FirstHeroId, long SecondHeroId, long Revision,
    string? ConfigRevision = null);
