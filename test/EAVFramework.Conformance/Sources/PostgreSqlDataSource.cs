using System.Data.Common;
using EAVFramework.DataSources.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EAVFramework.Conformance.Sources;

public sealed class PostgreSqlDataSource : ServerDataSource
{
    private const string Password = "Bigs3cRet";

    public override string Name => "PostgreSql";

    /// <summary>A PostgreSQL timestamp counts microseconds.</summary>
    public override TimeSpan SmallestTimeStep => TimeSpan.FromMicroseconds(1);

    public override bool KeepsTheZeroCharacter => false;

    /// <summary>It has a type for a duration.</summary>
    public override bool CountsWithMoments => true;

    public override bool ConvertsAnyType => false;

    public override bool ConvertsIdsWithoutHyphens => true;

    protected override ContainerServer Container { get; } =
        new("eavds-pg", "postgres:18.3", 5432, $"POSTGRES_PASSWORD={Password}");

    public override void Configure(DbContextOptionsBuilder options, string connectionString, string schema) =>
        options.UseEAVPostgreSql(connectionString, schema);

    protected override DbConnection CreateConnection(string connectionString) => new NpgsqlConnection(connectionString);

    protected override string ServerConnectionString(int port) => new NpgsqlConnectionStringBuilder
    {
        Host = "127.0.0.1",
        Port = port,
        Username = "postgres",
        Password = Password,
        Timeout = 60,
        CommandTimeout = 120
    }.ConnectionString;

    protected override string WithDatabase(string connectionString, string? name) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Database = name ?? "postgres" }.ConnectionString;

    protected override string CreateDatabaseSql(string name) => $"CREATE DATABASE \"{name}\"";

    protected override string DropDatabaseSql(string name) => $"DROP DATABASE \"{name}\" WITH (FORCE)";

    protected override void ClearPool(DbConnection connection) => NpgsqlConnection.ClearPool((NpgsqlConnection)connection);
}
