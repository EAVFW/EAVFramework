using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EAVFramework.Conformance.Sources;

public sealed class SqlServerDataSource : ServerDataSource
{
    private const string Password = "Bigs3cRet";

    public override string Name => "SqlServer";

    protected override ContainerServer Container { get; } = new("eavds-mssql", "mcr.microsoft.com/mssql/server:2022-latest", 1433,
        "ACCEPT_EULA=Y", $"MSSQL_SA_PASSWORD={Password}", "MSSQL_PID=Developer", "MSSQL_MEMORY_LIMIT_MB=4096");

    // As apps have always written it: without UseEAVSqlServer, SQL Server is the data source.
    public override bool IgnoresSpacesAtTheEnd => true;

    public override bool CutsSpacesThatDoNotFit => true;

    public override bool SpellsLettersOut => true;

    public override bool CountsEmojiAsTwo => true;

    public override bool KeepsMoreThanFourDecimals => false;

    /// <summary>The last six bytes of a uniqueidentifier count most.</summary>
    public override bool SortsIdsAsText => false;

    public override bool RenewsRowVersionsItself => true;

    /// <summary>DATEDIFF returns an int, and fails when it does not fit.</summary>
    public override bool CountsSecondsIn32Bits => true;

    /// <summary>The function returns an int, although it is declared as a decimal.</summary>
    public override bool NeedsACastToCompareSeconds => true;

    public override bool CutsAfterAnId => true;

    public override void Configure(DbContextOptionsBuilder options, string connectionString, string schema) =>
        options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__MigrationsHistory", schema))
            .ReplaceService<IMigrationsAssembly, DbSchemaAwareMigrationAssembly>()
            .ReplaceService<IModelCacheKeyFactory, DynamicContextModelCacheKeyFactory>();

    protected override DbConnection CreateConnection(string connectionString) => new SqlConnection(connectionString);

    protected override string ServerConnectionString(int port) => new SqlConnectionStringBuilder
    {
        DataSource = $"127.0.0.1,{port}",
        UserID = "sa",
        Password = Password,
        TrustServerCertificate = true,
        ConnectTimeout = 60,
        CommandTimeout = 120
    }.ConnectionString;

    protected override string WithDatabase(string connectionString, string? name) =>
        new SqlConnectionStringBuilder(connectionString) { InitialCatalog = name ?? "master" }.ConnectionString;

    // The data is thrown away, so a commit need not wait for the disk.
    protected override string CreateDatabaseSql(string name) =>
        $"CREATE DATABASE [{name}]; ALTER DATABASE [{name}] SET RECOVERY SIMPLE; ALTER DATABASE [{name}] SET DELAYED_DURABILITY = FORCED;";

    protected override string DropDatabaseSql(string name) =>
        $"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}];";

    protected override void ClearPool(DbConnection connection) => SqlConnection.ClearPool((SqlConnection)connection);
}
