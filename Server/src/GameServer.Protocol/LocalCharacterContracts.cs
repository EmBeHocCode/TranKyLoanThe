using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record LocalProfile(long Uid, [property: JsonPropertyName("uname")] string Name,
    [property: JsonPropertyName("utid")] int TemplateId,
    [property: JsonPropertyName("create_time")] long CreatedAt,
    [property: JsonPropertyName("formation_slot")] int? FormationSlot, long Revision,
    [property: JsonPropertyName("guide_id")] int GuideId, int Level, int Exp, long Execution, long Copper, long Gold)
{
    public string Status => "ok";
    [JsonPropertyName("rename_count")] public int RenameCount { get; init; }
    [JsonPropertyName("head_frame")] public int HeadFrame { get; init; }
    [JsonPropertyName("owned_frames")] public IReadOnlyList<int> OwnedFrames { get; init; } = Array.Empty<int>();
    [JsonPropertyName("execution_tick")] public int ExecutionTick => 0;
}

public sealed record HeroEntry(long Id, int TemplateId, int Level, bool IsMain, int? Slot)
{
    public int PrototypeId { get; init; }
    public int EvolveStep { get; init; }
}
public sealed record RosterView(IReadOnlyList<HeroEntry> Heroes)
{
    public int? HeroCapacity { get; init; }
}
public sealed record CreateLocalProfile(int TemplateId, string? Name);
public sealed record UpdateLocalFormation(int Slot, long Revision, long? HeroId = null);
public sealed record RenameLocalCharacter(string? Name, long Revision);
public sealed record ChangeHeadFrame(int? FrameId, long Revision);
