using System;
using System.Collections.Generic;
using System.Linq;

namespace TranKyLoanThe.GameServer.Battle
{
    public sealed class HeroDefinition
    {
        public HeroDefinition(string id, string name, string role, int hp, int attack, int defense, int speed)
        {
            Id = id;
            Name = name;
            Role = role;
            MaxHp = hp;
            Attack = attack;
            Defense = defense;
            Speed = speed;
        }

        public string Id { get; }
        public string Name { get; }
        public string Role { get; }
        public int MaxHp { get; }
        public int Attack { get; }
        public int Defense { get; }
        public int Speed { get; }
    }

    public static class Roster
    {
        public static IReadOnlyList<HeroDefinition> Heroes { get; } = Array.AsReadOnly(new[]
        {
            new HeroDefinition("guard", "Thạch Vệ", "Hộ vệ", 125, 17, 7, 10),
            new HeroDefinition("blade", "Thanh Phong", "Đột kích", 83, 25, 3, 17),
            new HeroDefinition("healer", "Vân Y", "Hồi phục", 92, 16, 4, 13)
        });

        public static bool ValidLineup(IReadOnlyList<string>? lineup)
        {
            return lineup != null && lineup.Count == Heroes.Count &&
                   lineup.Distinct(StringComparer.Ordinal).Count() == Heroes.Count &&
                   lineup.All(id => Heroes.Any(hero => hero.Id == id));
        }
    }

    public sealed class UnitSnapshot
    {
        public UnitSnapshot(string id, string side, int slot, string heroId, string name, int hp, int maxHp, int rage, bool guarded)
        {
            Id = id;
            Side = side;
            Slot = slot;
            HeroId = heroId;
            Name = name;
            Hp = hp;
            MaxHp = maxHp;
            Rage = rage;
            Guarded = guarded;
        }

        public string Id { get; }
        public string Side { get; }
        public int Slot { get; }
        public string HeroId { get; }
        public string Name { get; }
        public int Hp { get; }
        public int MaxHp { get; }
        public int Rage { get; }
        public bool Guarded { get; }
    }

    public sealed class BattleEvent
    {
        public BattleEvent(int sequence, int round, string action, int amount, UnitSnapshot actor, UnitSnapshot target)
        {
            Sequence = sequence;
            Round = round;
            Action = action;
            Amount = amount;
            Actor = actor;
            Target = target;
        }

        public int Sequence { get; }
        public int Round { get; }
        public string Action { get; }
        public int Amount { get; }
        public UnitSnapshot Actor { get; }
        public UnitSnapshot Target { get; }
    }

    public sealed class BattleReplay
    {
        public BattleReplay(int seed, string winner, IReadOnlyList<UnitSnapshot> start,
            IReadOnlyList<BattleEvent> events, IReadOnlyList<UnitSnapshot> end)
        {
            Seed = seed;
            Winner = winner;
            Start = start;
            Events = events;
            End = end;
        }

        public string RulesVersion => "arena-1";
        public int Seed { get; }
        public string Winner { get; }
        public IReadOnlyList<UnitSnapshot> Start { get; }
        public IReadOnlyList<BattleEvent> Events { get; }
        public IReadOnlyList<UnitSnapshot> End { get; }
    }

    public static class BattleEngine
    {
        private const int RageLimit = 3;
        private const int RoundLimit = 30;

        private sealed class Unit
        {
            public Unit(string side, int slot, HeroDefinition hero)
            {
                Side = side;
                Slot = slot;
                Hero = hero;
                Hp = hero.MaxHp;
            }

            public string Side { get; }
            public int Slot { get; }
            public HeroDefinition Hero { get; }
            public int Hp { get; set; }
            public int Rage { get; set; }
            public bool Guarded { get; set; }

            public UnitSnapshot Snapshot()
            {
                return new UnitSnapshot(Side + ":" + Slot, Side, Slot, Hero.Id, Hero.Name, Hp, Hero.MaxHp, Rage, Guarded);
            }
        }

        public static BattleReplay Simulate(IReadOnlyList<string> host, IReadOnlyList<string> guest, int seed)
        {
            if (!Roster.ValidLineup(host) || !Roster.ValidLineup(guest))
                throw new ArgumentException("Each side must submit all three distinct heroes.");

            var units = MakeTeam(host, "host").Concat(MakeTeam(guest, "guest")).ToArray();
            var start = units.Select(unit => unit.Snapshot()).ToArray();
            var replay = new List<BattleEvent>();
            for (int round = 1; round <= RoundLimit; round++)
            {
                string first = ((seed ^ round) & 1) == 0 ? "host" : "guest";
                var order = units.Where(unit => unit.Hp > 0).OrderByDescending(unit => unit.Hero.Speed)
                    .ThenBy(unit => unit.Side == first ? 0 : 1).ThenBy(unit => unit.Slot).ToArray();

                foreach (var actor in order)
                {
                    if (actor.Hp == 0) continue;
                    var opponents = units.Where(unit => unit.Side != actor.Side && unit.Hp > 0).ToArray();
                    if (opponents.Length == 0) break;
                    replay.Add(Act(actor, opponents, units, round, replay.Count + 1));
                    if (opponents.All(unit => unit.Hp == 0))
                        return new BattleReplay(seed, actor.Side, start, replay.AsReadOnly(),
                            units.Select(unit => unit.Snapshot()).ToArray());
                }
            }
            return new BattleReplay(seed, "draw", start, replay.AsReadOnly(), units.Select(unit => unit.Snapshot()).ToArray());
        }

        private static IEnumerable<Unit> MakeTeam(IReadOnlyList<string> order, string side)
        {
            for (int i = 0; i < order.Count; i++)
                yield return new Unit(side, i, Roster.Heroes.Single(hero => hero.Id == order[i]));
        }

        private static BattleEvent Act(Unit actor, Unit[] opponents, Unit[] units, int round, int sequence)
        {
            bool skill = actor.Rage == RageLimit;
            if (skill && actor.Hero.Id == "healer")
            {
                var ally = units.Where(unit => unit.Side == actor.Side && unit.Hp > 0 && unit.Hp < unit.Hero.MaxHp)
                    .OrderBy(unit => (double)unit.Hp / unit.Hero.MaxHp).ThenBy(unit => unit.Slot).FirstOrDefault();
                if (ally != null)
                {
                    int healing = Math.Min(ally.Hero.MaxHp - ally.Hp, actor.Hero.Attack + 16);
                    ally.Hp += healing;
                    actor.Rage = 0;
                    return new BattleEvent(sequence, round, "heal", healing, actor.Snapshot(), ally.Snapshot());
                }
                skill = false;
            }

            var target = skill && actor.Hero.Id == "blade"
                ? opponents.OrderBy(unit => unit.Hp).ThenBy(unit => unit.Slot).First()
                : opponents.OrderBy(unit => unit.Slot).First();
            int damage = Math.Max(1, actor.Hero.Attack * (skill ? 2 : 1) - target.Hero.Defense);
            if (target.Guarded) damage = (damage + 1) / 2;
            target.Guarded = false;
            damage = Math.Min(damage, target.Hp);
            target.Hp -= damage;
            actor.Rage = skill ? 0 : Math.Min(RageLimit, actor.Rage + 1);
            if (skill && actor.Hero.Id == "guard") actor.Guarded = true;
            return new BattleEvent(sequence, round, skill ? "skill" : "attack", damage, actor.Snapshot(), target.Snapshot());
        }
    }
}
