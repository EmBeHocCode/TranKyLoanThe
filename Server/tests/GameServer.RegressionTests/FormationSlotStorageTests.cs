using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Formation;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed class FormationSlotStorageTests
{
    [Fact]
    public void VacantSlotChecksLevelPrototypeOwnershipAndRevision()
    {
        var path = Path.Combine(Environment.GetEnvironmentVariable("TRANKY_TEST_ARTIFACTS") ?? Path.GetTempPath(),
            $"formation-{Guid.NewGuid():N}.sqlite3");
        var accountStore = new SqliteAccountStore(path);
        accountStore.Initialize();
        var owner = accountStore.CreatePlayer("formation_owner","fixture-hash");
        var other = accountStore.CreatePlayer("formation_other","fixture-hash");
        var profiles = new ProfileStorageFixture(path);
        profiles.Initialize();
        var first = profiles.Create(owner.Id,1,"An");
        var second = profiles.Create(other.Id,2,"Binh");
        var deployed = profiles.SetFormation(owner.Id,1,first.Revision);

        var database = new SqliteDatabase(path);
        using (var db = database.Open())
        using (var tx = db.BeginTransaction(deferred: false))
        {
            // Synthetic ownership cases. No acquisition path is seeded at server startup.
            SqliteDatabase.Execute(db,tx,"""
                INSERT INTO hero_instances(id,character_id,template_id,prototype_id,is_main)
                VALUES(11,$owner,100,100,0),(12,$owner,101,100,0),(13,$owner,102,102,0),(14,$other,103,103,0);
                """, ("$owner",first.Uid), ("$other",second.Uid));
            tx.Commit();
        }

        var input = path + ".rules.json";
        File.WriteAllText(input,"""
            {"baseline":"1.4.4199","record":1,"table":"current_config","fields":{"battle_number_limit":"1|1,1|2,2|3,16|4,24|5,28|6"}}
            """);
        var catalog = new FormationPolicyCatalog(new SqliteDatabase(path + ".catalog.sqlite3"));
        catalog.Initialize(input);
        var formation = new FormationService(new SqliteCharacterRepository(database),catalog);
        var slots = formation.ReadMainSlots(owner.Id);
        Assert.Equal([1,1,2,16,24,28],slots.Slots.Select(slot => slot.RequiredLevel));
        Assert.True(slots.Slots[1].Unlocked);
        Assert.False(slots.Slots[2].Unlocked);
        Assert.Equal("hero_unavailable",Assert.Throws<GameFault>(() =>
            formation.PlaceHero(owner.Id,2,14,deployed.Revision)).Code);
        Assert.Equal("slot_locked",Assert.Throws<GameFault>(() =>
            formation.PlaceHero(owner.Id,3,11,deployed.Revision)).Code);
        var saved = formation.PlaceHero(owner.Id,2,11,deployed.Revision);
        Assert.Equal(11,saved.Slots[1].HeroId);
        var reader=new SqliteCharacterRepository(database);
        Assert.Equal(new TownHero(2,100),Assert.Single(reader.Read(owner.Id)!.TownHeroes));
        Assert.Empty(reader.Read(other.Id)!.TownHeroes);
        Assert.Equal(deployed.Revision+1,saved.Revision);
        Assert.Equal(saved.Revision,formation.PlaceHero(owner.Id,2,11,deployed.Revision).Revision);
        Assert.Equal("slot_occupied",Assert.Throws<GameFault>(() =>
            formation.PlaceHero(owner.Id,2,13,saved.Revision)).Code);

        using (var db = database.Open())
        using (var tx = db.BeginTransaction(deferred: false))
        {
            SqliteDatabase.Execute(db,tx,"UPDATE characters SET level=2 WHERE id=$id",("$id",first.Uid));
            tx.Commit();
        }
        Assert.Equal("formation_duplicate_prototype",Assert.Throws<GameFault>(() =>
            formation.PlaceHero(owner.Id,3,12,saved.Revision)).Code);
        var occupied = formation.PlaceHero(owner.Id,3,13,saved.Revision);
        Assert.Equal(13,occupied.Slots[2].HeroId);

        var swap = new SwapFormationHeroes(2,3,11,13,occupied.Revision);
        Assert.Equal("formation_changed",Assert.Throws<GameFault>(() =>
            formation.Swap(owner.Id,swap with { FirstHeroId = 14 })).Code);
        var exchanged = formation.Swap(owner.Id,swap);
        Assert.Equal(13,exchanged.Slots[1].HeroId);
        Assert.Equal(new[]{new TownHero(2,102),new TownHero(3,100)},reader.Read(owner.Id)!.TownHeroes);
        Assert.Equal(11,exchanged.Slots[2].HeroId);
        Assert.Equal(occupied.Revision+1,exchanged.Revision);
        Assert.Equal(exchanged.Revision,formation.Swap(owner.Id,swap).Revision);
        Assert.Equal("stale_profile",Assert.Throws<GameFault>(() =>
            formation.Swap(owner.Id,new(3,2,13,11,occupied.Revision))).Code);
        Assert.Equal("stale_profile",Assert.Throws<GameFault>(() =>
            formation.PlaceHero(owner.Id,2,13,occupied.Revision,11)).Code);
        Assert.Equal("slot_unavailable",Assert.Throws<GameFault>(() =>
            formation.Swap(owner.Id,swap with { FirstSlot = 1 })).Code);
        var restarted = new FormationService(new SqliteCharacterRepository(new SqliteDatabase(path)),catalog);
        Assert.Equal(exchanged.Slots.ToArray(),restarted.ReadMainSlots(owner.Id).Slots.ToArray());

        Assert.Equal("hero_unavailable",Assert.Throws<GameFault>(() =>
            formation.PlaceHero(owner.Id,3,14,exchanged.Revision,11)).Code);
        Assert.Equal("formation_changed",Assert.Throws<GameFault>(() =>
            formation.PlaceHero(owner.Id,3,12,exchanged.Revision,13)).Code);
        Assert.Equal("formation_duplicate_prototype",Assert.Throws<GameFault>(() =>
            formation.PlaceHero(owner.Id,2,12,exchanged.Revision,13)).Code);
        var replaced = formation.PlaceHero(owner.Id,3,12,exchanged.Revision,11);
        Assert.Equal(12,replaced.Slots[2].HeroId);
        Assert.Equal(exchanged.Revision+1,replaced.Revision);
        Assert.Equal(replaced.Revision,formation.PlaceHero(owner.Id,3,12,exchanged.Revision,11).Revision);
        Assert.Equal("stale_profile",Assert.Throws<GameFault>(() =>
            restarted.PlaceHero(owner.Id,3,12,exchanged.Revision,14)).Code);
        Assert.Equal("stale_profile",Assert.Throws<GameFault>(() =>
            restarted.PlaceHero(owner.Id,3,12,exchanged.Revision)).Code);
        Assert.Equal(replaced.Revision,restarted.PlaceHero(owner.Id,3,12,exchanged.Revision,11,slots.ConfigRevision).Revision);
        Assert.Equal("stale_profile",Assert.Throws<GameFault>(() =>
            formation.PlaceHero(owner.Id,3,11,exchanged.Revision,12)).Code);
        Assert.Equal(replaced.Slots.ToArray(),restarted.ReadMainSlots(owner.Id).Slots.ToArray());
        var snapshot = restarted.ReadSnapshot(owner.Id);
        Assert.Equal(replaced.Revision, snapshot.Profile.Revision);
        Assert.Equal(new[]{new TownHero(2,102),new TownHero(3,101)},snapshot.Profile.TownHeroes);
        Assert.Equal(replaced.Slots.ToArray(), snapshot.Formation.Slots.ToArray());
        Assert.Equal(3, snapshot.Roster.Heroes.Single(hero => hero.Id == 12).Slot);
        Assert.Null(snapshot.Roster.Heroes.Single(hero => hero.Id == 11).Slot);
        Assert.DoesNotContain(snapshot.Roster.Heroes, hero => hero.Id == 14);
    }
}
