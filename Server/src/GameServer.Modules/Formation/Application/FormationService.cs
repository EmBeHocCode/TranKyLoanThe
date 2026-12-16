using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Formation;

public sealed class FormationService(SqliteCharacterRepository repository, FormationPolicyCatalog? catalog = null,
    SqliteAssetRepository? assets = null, HeroAttributes? attributes = null)
{
    // FormationData.attack_sep_list, also used by FormationPanel. This is
    // display/serialization order, not a decision about combat initiative.
    private static readonly int[] BattleCells=[3,6,9,2,5,8];

    public LineupReceipt Arrange(string accountId,SaveBattleLineup request)
    {
        if (request.Heroes is not {Length:6} || request.Heroes.Any(id=>id<0) || request.ConfigRevision is not {Length:64})
            throw new GameFault(400,"invalid_lineup");
        var rules=catalog?.BattlePositions();
        return (assets??throw new GameFault(503,"assets_unavailable")).Arrange(accountId,request,rules?.Revision,
            rules==null ? [] : BattleCells.Select(p=>(p,rules.Levels[p])).ToArray());
    }

    public RemovalResult Remove(string accountId, RemoveFromFormation request)
    {
        if (request.Slot is < 2 or > 6 || request.HeroId < 1) throw new GameFault(400,"slot_unavailable");
        var policy = catalog?.Discharge() ?? throw new GameFault(503,"discharge_policy_unavailable");
        return (assets ?? throw new GameFault(503,"assets_unavailable"))
            .Remove(accountId,request,policy.Revision,policy.MinimumLevel);
    }

    public LocalProfile PlaceStarter(string accountId, int slot, long revision, long? heroId = null)
    {
        if (slot != 1) throw new GameFault(400, "slot_unavailable");
        if (revision < 1) throw new GameFault(400, "invalid_revision");
        return repository.SetFormation(accountId, slot, revision, heroId);
    }

    public MainFormationView ReadMainSlots(string accountId) =>
        Board(ReadSchedule(),repository.ReadMainFormation(accountId));

    private MainFormationView Board(FormationSchedule schedule, FormationState state) =>
        new MainFormationView(state.Revision,schedule.Slots.Select(rule =>
            new MainFormationSlot(rule.Slot,rule.MinLevel,state.Level>=rule.MinLevel,
                state.HeroesBySlot.TryGetValue(rule.Slot,out var hero) ? hero : null)).ToArray())
            { DischargeLevel = catalog?.Discharge()?.MinimumLevel, ConfigRevision=schedule.Revision };

    public FormationSnapshot ReadSnapshot(string accountId)
    {
        var schedule = ReadSchedule();
        var (profile, roster) = repository.ReadFormationSnapshot(accountId);
        roster=attributes?.Apply(roster) ?? roster;
        var positions = roster.Heroes.Where(hero => hero.Slot.HasValue)
            .ToDictionary(hero => hero.Slot!.Value, hero => hero.Id);
        var board=Board(schedule,new(profile.Revision,profile.Level,positions));
        if (catalog?.BattlePositions() is { } rules)
        {
            var saved=roster.Heroes.Where(h=>h.Slot!=null && h.BattlePosition!=null)
                .ToDictionary(h=>h.BattlePosition!.Value,h=>h.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            board=board with { Lineup=new(rules.Revision,BattleCells.Select(p=>
                new BattleCell(p,rules.Levels[p],saved.GetValueOrDefault(p))).ToArray()) };
        }
        return new FormationSnapshot(profile, roster, board,schedule.Revision);
    }

    public MainFormationView PlaceHero(string accountId, int slot, long heroId, long revision,
        long? expectedHeroId = null, string? configRevision = null)
    {
        if (revision < 1) throw new GameFault(400,"invalid_revision");
        if (heroId < 1 || expectedHeroId is < 1 || expectedHeroId == heroId)
            throw new GameFault(400, "invalid_hero");
        var schedule = ReadSchedule(configRevision);
        var rule = schedule.Slots.FirstOrDefault(rule => rule.Slot == slot && slot > 1)
            ?? throw new GameFault(400,"slot_unavailable");
        return Board(schedule,repository.PlaceOwnedHero(accountId,slot,rule.MinLevel,heroId,revision,
            expectedHeroId,schedule.Revision));
    }

    public MainFormationView Swap(string accountId, SwapFormationHeroes request)
    {
        if (request.Revision < 1) throw new GameFault(400, "invalid_revision");
        if (request.FirstSlot < 2 || request.SecondSlot < 2 || request.FirstSlot == request.SecondSlot)
            throw new GameFault(400, "slot_unavailable");
        if (request.FirstHeroId < 1 || request.SecondHeroId < 1 || request.FirstHeroId == request.SecondHeroId)
            throw new GameFault(400, "invalid_hero");
        var schedule = ReadSchedule(request.ConfigRevision);
        var first = schedule.Slots.FirstOrDefault(slot => slot.Slot == request.FirstSlot);
        var second = schedule.Slots.FirstOrDefault(slot => slot.Slot == request.SecondSlot);
        if (first is null || second is null) throw new GameFault(400, "slot_unavailable");
        return Board(schedule,repository.SwapOwnedHeroes(accountId,request,Math.Max(first.MinLevel,second.MinLevel),
            schedule.Revision));
    }

    private FormationSchedule ReadSchedule(string? expected = null)
    {
        var schedule = catalog?.Read() ?? throw new GameFault(503,"formation_policy_unavailable");
        if (expected != null && expected != schedule.Revision) throw new GameFault(409,"catalog_changed");
        return schedule;
    }
}
