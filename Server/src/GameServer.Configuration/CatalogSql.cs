namespace TranKyLoanThe.GameServer.Configuration;

internal static class CatalogSql
{
    public static string Read(string name)
    {
        using var script = typeof(CatalogSql).Assembly.GetManifestResourceStream($"catalog/{name}")
            ?? throw new InvalidOperationException($"Missing catalog SQL {name}.");
        using var reader = new StreamReader(script);
        return reader.ReadToEnd();
    }
}
