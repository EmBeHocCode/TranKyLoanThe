namespace TranKyLoanThe.GameServer.Protocol;

public sealed record MainFormationSlot(int Slot, int RequiredLevel, bool Unlocked, long? HeroId);
public sealed record MainFormationView(long Revision, IReadOnlyList<MainFormationSlot> Slots);
public sealed record PlaceFormationHero(long HeroId, long Revision);
public sealed record SwapFormationHeroes(int FirstSlot, int SecondSlot, long FirstHeroId, long SecondHeroId, long Revision);
