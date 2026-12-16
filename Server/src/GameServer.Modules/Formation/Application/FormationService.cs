using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Formation;

public sealed class FormationService(SqliteCharacterRepository repository, FormationPolicyCatalog? catalog = null,
    SqliteAssetRepository? assets = null, HeroAttributes? attributes = null)
{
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

    public MainFormationView ReadMainSlots(string accountId)
    {
        var schedule = ReadSchedule();
        var state = repository.ReadMainFormation(accountId);
        return new MainFormationView(state.Revision,schedule.Slots.Select(rule =>
            new MainFormationSlot(rule.Slot,rule.MinLevel,state.Level>=rule.MinLevel,
                state.HeroesBySlot.TryGetValue(rule.Slot,out var hero) ? hero : null)).ToArray())
            { DischargeLevel = catalog?.Discharge()?.MinimumLevel };
    }

    public FormationSnapshot ReadSnapshot(string accountId)
    {
        var schedule = ReadSchedule();
        var (profile, roster) = repository.ReadFormationSnapshot(accountId);
        roster=attributes?.Apply(roster) ?? roster;
        var positions = roster.Heroes.Where(hero => hero.Slot.HasValue)
            .ToDictionary(hero => hero.Slot!.Value, hero => hero.Id);
        var slots = schedule.Slots.Select(rule => new MainFormationSlot(rule.Slot, rule.MinLevel,
            profile.Level >= rule.MinLevel, positions.TryGetValue(rule.Slot, out long heroId) ? heroId : null));
        return new FormationSnapshot(profile, roster, new MainFormationView(profile.Revision, slots.ToArray())
            { DischargeLevel = catalog?.Discharge()?.MinimumLevel },
            schedule.Revision);
    }

    public MainFormationView PlaceHero(string accountId, int slot, long heroId, long revision, long? expectedHeroId = null)
    {
        if (revision < 1) throw new GameFault(400,"invalid_revision");
        if (heroId < 1 || expectedHeroId is < 1 || expectedHeroId == heroId)
            throw new GameFault(400, "invalid_hero");
        var schedule = ReadSchedule();
        var rule = schedule.Slots.FirstOrDefault(rule => rule.Slot == slot && slot > 1)
            ?? throw new GameFault(400,"slot_unavailable");
        repository.PlaceOwnedHero(accountId,slot,rule.MinLevel,heroId,revision,expectedHeroId);
        return ReadMainSlots(accountId);
    }

    public MainFormationView Swap(string accountId, SwapFormationHeroes request)
    {
        if (request.Revision < 1) throw new GameFault(400, "invalid_revision");
        if (request.FirstSlot < 2 || request.SecondSlot < 2 || request.FirstSlot == request.SecondSlot)
            throw new GameFault(400, "slot_unavailable");
        if (request.FirstHeroId < 1 || request.SecondHeroId < 1 || request.FirstHeroId == request.SecondHeroId)
            throw new GameFault(400, "invalid_hero");
        var schedule = ReadSchedule();
        var first = schedule.Slots.FirstOrDefault(slot => slot.Slot == request.FirstSlot);
        var second = schedule.Slots.FirstOrDefault(slot => slot.Slot == request.SecondSlot);
        if (first is null || second is null) throw new GameFault(400, "slot_unavailable");
        repository.SwapOwnedHeroes(accountId, request, Math.Max(first.MinLevel, second.MinLevel));
        return ReadMainSlots(accountId);
    }

    private FormationSchedule ReadSchedule() => catalog?.Read()
        ?? throw new GameFault(503,"formation_policy_unavailable");
}
