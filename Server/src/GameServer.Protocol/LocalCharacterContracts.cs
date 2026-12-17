using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

// A presentation hint only. Mutations continue to check their own authoritative rules.
public sealed record LevelUnlocks(string Revision, int Level, int[] Open);

// A built-in visual only. Never grants a wardrobe item, an attribute or a skill.
public sealed record DefaultAppearance(int TemplateId, int InitialQuality, int Sex, int FashionId, string Revision);

public sealed record TownHero(int Slot, int TemplateId);

public sealed record FashionRight(int FashionId,int Level,long? ExpiresAt,bool Visual,bool Attribute)
{
    [JsonIgnore] public string? GrantRevision { get; init; }
    [JsonIgnore] public long AcquiredAt { get; init; }
    [JsonIgnore] public BrightBookSlot? Placement { get; init; }
}
public sealed record WardrobeSnapshot(string Revision,long ServerTime,int VisualId,int AttributeId,
    int StrengthLimit,IReadOnlyList<FashionRight> Owned)
{
    // Absent means locked or unavailable. An empty array is a verified empty book.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<BrightBookSlot>? BrightBook { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public BookEffects? BrightBookEffects { get; init; }
}
public sealed record BookEffects(string Revision,int[] Lines,int Gifts,double AttackDescription,
    double AngerDescription,IReadOnlyDictionary<int,long> Affixes);
public sealed record BrightBookSlot(int BookId,int SlotId,int FashionId);
// Positive FashionId equips from the bag. A positive SourceSlotId moves
// or swaps on the same page. Both zero unequip the addressed slot.
public sealed record ChangeBookSlot(int BookId,int SlotId,
    [property: JsonRequired] int FashionId,[property: JsonRequired] int SourceSlotId,
    long Revision,string CatalogRevision);
public sealed record ChangeFashion(int FashionId,string Slot,long Revision,string CatalogRevision);

public sealed record LocalProfile(long Uid, [property: JsonPropertyName("uname")] string Name,
    [property: JsonPropertyName("utid")] int TemplateId,
    [property: JsonPropertyName("create_time")] long CreatedAt,
    [property: JsonPropertyName("formation_slot")] int? FormationSlot, long Revision,
    [property: JsonPropertyName("guide_id")] int GuideId, int Level, long Exp, long Execution, long Copper, long Gold)
{
    public string Status => "ok";
    public LevelUnlocks? LevelUnlocks { get; init; }
    // Only project a reminder from the same profile read. No device clock or
    // independent fallback when the server clock or unlock catalog is absent.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public RebelReminderWindow? RebelReminder =>
        LevelUnlocks is { } gates && gates.Level == Level && ExecutionServerTime is long now
            ? RebelReminderWindow.For(gates, now) : null;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public DefaultAppearance? DefaultAppearance { get; init; }
    [JsonIgnore] public IReadOnlyList<FashionRight> FashionRights { get; init; } = Array.Empty<FashionRight>();
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public WardrobeSnapshot? Wardrobe { get; init; }
    public IReadOnlyList<TownHero> TownHeroes { get; init; } = Array.Empty<TownHero>();
    [JsonPropertyName("rename_count")] public int RenameCount { get; init; }
    [JsonPropertyName("head_frame")] public int HeadFrame { get; init; }
    [JsonPropertyName("owned_frames")] public IReadOnlyList<int> OwnedFrames { get; init; } = Array.Empty<int>();
    [JsonPropertyName("execution_tick"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public long? ExecutionTick { get; init; }
    [JsonPropertyName("execution_server_time"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public long? ExecutionServerTime { get; init; }
    [JsonPropertyName("execution_limit"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? ExecutionLimit { get; init; }
    [JsonPropertyName("execution_interval"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? ExecutionInterval { get; init; }
    [JsonPropertyName("execution_revision"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? ExecutionRevision { get; init; }
}

public sealed record HeroEntry(long Id, int TemplateId, int Level, bool IsMain, int? Slot)
{
    public int PrototypeId { get; init; }
    public int EvolveStep { get; init; }
    [JsonIgnore] public int Star { get; init; }
    [JsonIgnore] public long OwnerRevision { get; init; }
    [JsonIgnore] public int? BattlePosition { get; init; }
    [JsonIgnore] public List<WornArm> Arms { get; } = [];
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public HeroAttributeView? Attributes { get; init; }
}
public sealed record WornArm(int TemplateId, int Position, int? Level, int RefinementLevel=0);
public sealed record HeroAttributeValue(int Key, double Current, double Growth, double? Preview);
// These are component values, never a complete battle rating.
public sealed record HeroAttributeView(string Revision, string OwnerRevision, string Scope, double WeightedRaw,
    HeroAttributeValue[] Values, int? PreviewRuleId, string? EvolutionRevision)
{
    // Partial getFcAsync contribution before the team sum. Never expose as LocalProfile.fc.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public double? HudComponentRaw { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int[]? ActiveUnionIds { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int[]? EvaluatedUnionIds { get; init; }
}
public sealed record RosterView(IReadOnlyList<HeroEntry> Heroes)
{
    public int? HeroCapacity { get; init; }
}
public sealed record CreateLocalProfile(int TemplateId, string? Name);
public sealed record UpdateLocalFormation(int Slot, long Revision, long? HeroId = null);
public sealed record RenameLocalCharacter(string? Name, long Revision);
public sealed record ChangeHeadFrame(int? FrameId, long Revision);

public sealed record StrengthenFashion(int FashionId,int Level,long Revision,string ConfigRevision,Guid RequestId);
public sealed record FashionStrengthQuote(int FashionId,int Level,int Limit,long Revision,string ConfigRevision,
    int MaterialId,int Required,long Held,long Cost,long Copper,string? Reason);
public sealed record FashionStrengthResult(int FashionId,int Level,long Revision,int MaterialId,int Spent,
    long Remaining,long CopperSpent,long CopperRemaining);
