using System.Data.Common;

namespace EAVFramework.Conformance.Sources;

/// <summary>
/// A data source with a server. The run gets a database of its own on it, and every app a schema in that
/// database. Set <c>EAV_CONFORMANCE_&lt;NAME&gt;</c> to the connection string of a server to use that one
/// instead of a container.
/// </summary>
public abstract class ServerDataSource : DataSource
{
    private readonly string database = $"conformance_{Guid.NewGuid():N}";

    private string EnvironmentVariable => $"EAV_CONFORMANCE_{Name.ToUpperInvariant()}";

    protected abstract ContainerServer Container { get; }

    protected abstract DbConnection CreateConnection(string connectionString);

    protected abstract string ServerConnectionString(int port);

    protected abstract string WithDatabase(string connectionString, string? name);

    protected abstract string CreateDatabaseSql(string name);

    protected abstract string DropDatabaseSql(string name);

    /// <summary>Closes the pooled connections, so that the database can be dropped.</summary>
    protected abstract void ClearPool(DbConnection connection);

    protected override async Task<string> StartAsync()
    {
        var server = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (string.IsNullOrEmpty(server))
            server = ServerConnectionString(await Container.StartAsync(port => CreateConnection(ServerConnectionString(port))));

        await using var connection = CreateConnection(server);
        await ExecuteAsync(connection, CreateDatabaseSql(database));
        return WithDatabase(server, database);
    }

    protected override async Task CleanUpAsync(string connectionString)
    {
        await using var pooled = CreateConnection(connectionString);
        ClearPool(pooled);

        await using var connection = CreateConnection(WithDatabase(connectionString, null));
        await ExecuteAsync(connection, DropDatabaseSql(database));
    }
}
