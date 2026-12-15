namespace TranKyLoanThe.GameServer.Persistence;

internal static class SqlMigration
{
    public static string Read(string resource)
    {
        using var stream = typeof(SqlMigration).Assembly.GetManifestResourceStream($"migrations/{resource}")
            ?? throw new InvalidOperationException($"Missing migration {resource}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
