using EAVFramework.DataSources.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EAVFramework.Conformance.Sources;

/// <summary>A file per app in a folder per run, next to the tests; always available.</summary>
public sealed class SqliteDataSource : DataSource
{
    public override string Name => "Sqlite";

    /// <summary>The collation NOCASE and the function lower know the letters of ASCII.</summary>
    public override bool IgnoresCaseInAllAlphabets => false;

    public override bool SortsAccentsAfterZ => true;

    /// <summary>A database is one file with one place to write.</summary>
    public override bool HasManyWriters => false;

    /// <summary>The provider of Entity Framework refuses it before version 10.</summary>
    public override bool SortsDecimals => EntityFrameworkVersion >= 10;

    /// <summary>The provider of Entity Framework refuses it before version 9.</summary>
    public override bool SumsDecimals => EntityFrameworkVersion >= 9;

    /// <summary>A column has a collation, and a result has none.</summary>
    public override bool IgnoresCaseOfResults => false;

    /// <summary>A decimal is kept as text, and 10 is not the text 10.0.</summary>
    public override bool FindsAWholeNumberAsADecimal => false;

    public override bool WritesAllDecimals => false;

    /// <summary>It would need a join that SQLite does not have.</summary>
    public override bool TakesFirstRecordsOnTwoLevels => false;

    /// <summary>It writes 0.0 as the whole number 0, which has no sign.</summary>
    public override bool KeepsMinusZero => false;

    /// <summary>A whole number has 64 bits, and a number divided by zero has no value.</summary>
    public override bool FailsWhenItCannotCount => false;

    public override bool ConvertsAnyType => false;

    public override bool RoundsTheExactNumber => false;

    public override bool ConvertsIdsInBraces => false;

    public override bool CutsSpacesWhenATextGetsShorter => false;

    private static int EntityFrameworkVersion => typeof(DbContext).Assembly.GetName().Version!.Major;

    public override void Configure(DbContextOptionsBuilder options, string connectionString, string schema) =>
        options.UseEAVSqlite(connectionString, schema);

    protected override string ConnectionStringFor(string folder, string name) =>
        new SqliteConnectionStringBuilder { DataSource = Path.Combine(folder, $"{name}.db") }.ConnectionString;

    protected override Task<string> StartAsync() => Task.FromResult(Directory.CreateDirectory(
        Path.Combine(AppContext.BaseDirectory, "databases", Guid.NewGuid().ToString("N"))).FullName);

    protected override Task CleanUpAsync(string folder)
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
        return Task.CompletedTask;
    }
}
