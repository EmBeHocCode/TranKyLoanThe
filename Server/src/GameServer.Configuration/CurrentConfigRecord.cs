using System.Text.Json;

namespace TranKyLoanThe.GameServer.Configuration;

internal static class CurrentConfigRecord
{
    public static JsonElement ReadFields(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = document.RootElement;
        if (root.GetProperty("baseline").GetString() != "1.4.4199" ||
            root.GetProperty("table").GetString() != "current_config" ||
            root.GetProperty("record").GetInt32() != 1)
            throw new InvalidDataException("Expected current_config record 1 from baseline 1.4.4199.");
        return root.GetProperty("fields").Clone();
    }
}
