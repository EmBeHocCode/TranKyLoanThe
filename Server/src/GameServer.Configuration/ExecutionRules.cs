using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Persistence;

namespace TranKyLoanThe.GameServer.Configuration;

public static class ExecutionRules
{
    // The raw current_config reader is deployment input. Do not accept limits
    // or elapsed time from a client request.
    public static ExecutionPolicy? Load(string? path,string? sha256)
    {
        if (path==null && sha256==null) return null;
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(sha256))
            throw new InvalidDataException("Execution rules require both reader and SHA-256.");
        var raw=File.ReadAllBytes(path);
        var revision=Convert.ToHexStringLower(SHA256.HashData(raw));
        if (!revision.Equals(sha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Execution reader revision mismatch.");
        using var doc=JsonDocument.Parse(raw,new JsonDocumentOptions {AllowDuplicateProperties=false});
        var root=doc.RootElement;
        // Lua cjson encodes an empty table as {}, while some exports use [].
        var missing=root.GetProperty("missing");
        bool complete=missing.ValueKind switch {
            JsonValueKind.Array => missing.GetArrayLength()==0,
            JsonValueKind.Object => !missing.EnumerateObject().Any(),
            _ => false
        };
        if (root.GetProperty("version").GetString()!="1.4.4199" || root.TryGetProperty("error",out _) || !complete)
            throw new InvalidDataException("Incomplete execution reader.");
        var rows=root.GetProperty("tables").GetProperty("current_config");
        if (rows.GetArrayLength()!=1 || rows[0].GetProperty("id").GetInt32()!=1)
            throw new InvalidDataException("Expected current_config record 1.");
        static int Positive(string? value) =>
            int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out int n) && n>0
                ? n : throw new InvalidDataException("Invalid execution rule number.");
        var row=rows[0];
        int seconds=Positive(row.GetProperty("stamia_recovertime").GetString());
        var limits=new List<(int Level,int Limit)>();
        foreach (var pair in (row.GetProperty("stamia_recover_limit").GetString()??"").Split(','))
        {
            var parts=pair.Split('|');
            if (parts.Length!=2 || Positive(parts[0])<=limits.LastOrDefault().Level)
                throw new InvalidDataException("Invalid execution level schedule.");
            limits.Add((Positive(parts[0]),Positive(parts[1])));
        }
        return new(revision,seconds,limits.AsReadOnly());
    }
}
