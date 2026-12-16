using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Campaign;

// Inputs are complete server projections. A display lineup has neither the
// battle positions nor the final stats needed to create these records.
public sealed record WaveSkill(int Id,int Level);
public sealed record WaveFighter(int Id,int Position,bool Enemy,double Hp,double MaxHp,
    double Power,double RageBase,int RageLimit,int Country,bool Protagonist,
    double SkillRate,double TeamDamage,double LastDamage,int AbilityType,double AbilityDamage,
    double AbilityDefense,SortedDictionary<int,double> Stats,WaveSkill Common,WaveSkill? Angry);
public sealed record WaveStart(int AttackTurn,int Limit,bool MoreWaves,bool AutoAttack,
    uint[] Seeds,int Wave,WaveFighter[] Fighters);

// Local server format, deliberately independent of the client fight report.
// No HTTP entry point and no path from a recorded verdict to settlement.
public sealed class DirectWaveReplay(AssetCatalog catalog)
{
    private const string Format="direct-pve-1";
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties=false,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        PropertyNameCaseInsensitive=false,NumberHandling=JsonNumberHandling.Strict,
        RespectRequiredConstructorParameters=true,RespectNullableAnnotations=true
    };
    private sealed record Recording(string Format,string Revision,WaveStart Start,ReplayTurn[] Turns,
        BattleRandom.Draw[] Draws,int Round,int Result);

    public byte[] Run(WaveStart start,string expectedRevision)
    {
        var active=catalog.BattleSkills()??throw new InvalidDataException("Missing battle catalog.");
        if (active.Revision!=expectedRevision) throw new InvalidDataException("Battle catalog changed before dispatch.");
        return Simulate(start,active.Revision,active.Definitions,active.Damage);
    }

    // Reconstruct the exact request even after a config switch. Only an existing
    // receipt can succeed with an archived revision (checked inside the write).
    internal byte[] ForSettlement(WaveStart start,string revision)
    {
        if (revision is not {Length:64}) throw new InvalidDataException("Missing battle revision.");
        var rules=catalog.BattleSkills(revision)??throw new InvalidDataException("Missing battle catalog.");
        return Simulate(start,rules.Revision,rules.Definitions,rules.Damage);
    }

    // The digest must come from the independent server-side store. Recompute
    // every turn from the original seed rather than consuming recorded draws.
    public (int Round,int Result,ReplayTurn[] Turns) Verify(ReadOnlySpan<byte> bytes,ReadOnlySpan<byte> expectedHash)
    {
        if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes),expectedHash))
            throw new InvalidDataException("Recorded wave checksum mismatch.");
        var replay=Reproduce(bytes);
        return (replay.Round,replay.Result,replay.Turns);
    }

    internal (int Round,int Result,ReplayTurn[] Turns,ReplayPosition[] Positions,bool Mapped) Reproduce(ReadOnlySpan<byte> bytes)
    {
        Recording saved;
        try
        {
            saved=JsonSerializer.Deserialize<Recording>(bytes,Json)??throw new InvalidDataException("Empty wave.");
        }
        catch (JsonException e) { throw new InvalidDataException("Invalid wave recording.",e); }
        if (saved.Format!=Format || saved.Revision.Length!=64)
            throw new InvalidDataException("Unsupported wave format or revision.");
        var old=catalog.BattleSkills(saved.Revision)??throw new InvalidDataException("Historical skill catalog unavailable.");
        var actual=Simulate(saved.Start,old.Revision,old.Definitions,old.Damage);
        if (!bytes.SequenceEqual(actual)) throw new InvalidDataException("Recorded wave diverges from simulation.");
        // Use the verified initial positions and historical grid, never today's
        // roster. Enemy cells are outside the player's FormationPanel.
        var cells=old.Grid?.ToDictionary(p=>p.Value,p=>p.Key);
        var positions=saved.Start.Fighters.Select(f=>new ReplayPosition(f.Id,f.Enemy,f.Position,
            !f.Enemy && cells!=null && cells.TryGetValue(f.Position,out int cell) ? cell : null)).ToArray();
        return (saved.Round,saved.Result,saved.Turns,positions,old.Grid!=null);
    }

    // Dispatch uses the same construction as verification. Do not call Next(),
    // draw RNG, apply skill costs or persist anything during this check.
    internal static void ValidateDispatch(WaveStart start,IReadOnlyDictionary<int,SkillDefinition> definitions,
        PveDamageRules damage)
    {
        if (start.Wave!=1 || start.MoreWaves || start.Seeds is not {Length:1})
            throw new GameFault(409,"unsupported_wave");
        try { Prepare(start,definitions,damage,true); }
        catch (NotSupportedException) { throw new GameFault(409,"unsupported_wave"); }
        catch (Exception e) when (e is InvalidDataException or ArgumentException)
        { throw new GameFault(409,"invalid_wave"); }
    }

    private static (PveWave Wave,RoleHealth[] Roles,BattleRandom Random) Prepare(WaveStart start,
        IReadOnlyDictionary<int,SkillDefinition> definitions,PveDamageRules? damage,bool dispatch)
    {
        if (damage==null || start.Fighters is not {Length:>=2 and <=50} || start.Seeds==null ||
            start.Wave<1 || start.Wave>start.Seeds.Length || start.Limit<1)
            throw new InvalidDataException("Incomplete direct wave.");
        var teams=new[]{new TeamShield(0),new TeamShield(0)};
        SkillInput Input(WaveSkill s,int type)
        {
            string? issue=s==null || s.Level<1 || !definitions.TryGetValue(s.Id,out var def) ? "battle_skill_unverified" :
                def.Type!=type ? "battle_skill_type_mismatch" :
                def.Children.Length>0 ? "battle_child_skill_unsupported" :
                def.Before.Length>0 || def.After.Length>0 ? "battle_skill_buffs_unsupported" :
                def.Attack==null ? "battle_attack_unverified" :
                def.Target==null ? "battle_target_unverified" :
                def.Channel==4 ? "battle_revival_unsupported" : null;
            if (issue!=null)
            {
                if (dispatch) throw new GameFault(409,issue);
                throw new InvalidDataException(issue);
            }
            return new SkillInput{Id=s!.Id,Level=s.Level};
        }
        RoleHealth Create(WaveFighter f)
        {
            if (f==null || f.RageLimit<0 || f.LastDamage<0 || f.Stats==null ||
                f.Stats.Any(p=>p.Key<=0 || !double.IsFinite(p.Value)))
                throw new InvalidDataException("Invalid fighter snapshot.");
            var skills=new List<SkillInput>{Input(f.Common,2)};
            if (f.Angry!=null) skills.Add(Input(f.Angry,1));
            var setup=new SkillSetup(definitions,skills);
            var unit=new AttackUnit(k=>f.Stats.GetValueOrDefault(k),f.Country,f.Protagonist,false,
                f.SkillRate,f.TeamDamage,f.LastDamage,f.AbilityType,f.AbilityDamage,f.AbilityDefense);
            var role=new RoundRole(f.Id,f.Position,f.Enemy,setup,new CombatRestrictions(),f.Power,
                f.RageBase,f.RageLimit,unit);
            return new RoleHealth(role,teams[f.Enemy ? 1 : 0],f.Hp,f.MaxHp,0,0);
        }
        var roles=start.Fighters.Select(Create).ToArray();
        var random=new BattleRandom(start.Seeds,start.Wave);
        var wave=new PveWave(roles,start.AttackTurn,start.Limit,start.MoreWaves,start.AutoAttack,random,damage);
        return (wave,roles,random);
    }

    private static byte[] Simulate(WaveStart start,string revision,IReadOnlyDictionary<int,SkillDefinition> definitions,
        PveDamageRules? damage)
    {
        var (wave,roles,random)=Prepare(start,definitions,damage,false);
        var turns=new List<ReplayTurn>();
        while (wave.Next() is { } action)
        {
            var cast=action.CanAct ? wave.ResolveDirect() : default;
            ReplayHit[] hits=cast.Hits?.Select(h=>new ReplayHit(h.Id,h.Reaction.Flags,h.Reaction.Damage,h.Reaction.Cure,
                h.Applied,h.PowerDelta,h.Reaction.Vampirism,h.Reaction.KillPower)).ToArray()??[];
            var states=roles.Select(h=>new ReplayState(h.Role.Id,h.Current,h.Role.Power,h.Role.Dead)).ToArray();
            turns.Add(new ReplayTurn(wave.Round,action.Actor.Id,action.Skill.Id,action.AttackIndex,cast.Fired,
                cast.CostDelta,cast.ActorGain,cast.Drain,hits,random.Trace.Count,states));
        }
        return JsonSerializer.SerializeToUtf8Bytes(new Recording(Format,revision,start,turns.ToArray(),
            random.Trace.ToArray(),wave.Round,wave.Result),Json);
    }
}
