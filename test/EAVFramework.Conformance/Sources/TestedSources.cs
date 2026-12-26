namespace EAVFramework.Conformance.Sources;

/// <summary>The data sources of the run. Each one starts when the first suite asks for it.</summary>
public static class TestedSources
{
    public static DataSource SqlServer { get; } = new SqlServerDataSource();

    public static DataSource PostgreSql { get; } = new PostgreSqlDataSource();

    public static DataSource Sqlite { get; } = new SqliteDataSource();

    public static async Task CleanUpAsync()
    {
        foreach (var source in new[] { SqlServer, PostgreSql, Sqlite })
            await source.CleanUpAsync();
    }
}
