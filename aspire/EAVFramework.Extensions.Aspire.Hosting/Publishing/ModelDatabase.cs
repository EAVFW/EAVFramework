#nullable enable

using EAVFramework.DataSources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.Extensions.Aspire.Hosting.Publishing
{
    /// <summary>
    /// The database a model is published to.
    /// </summary>
    internal abstract class ModelDatabase
    {
        public abstract string Name { get; }

        /// <summary>Creates the database unless it exists.</summary>
        public abstract Task CreateAsync(string modelPath, ILogger logger, CancellationToken cancellationToken);

        /// <summary>Creates the tables of the model, the permissions and the first administrator.</summary>
        public abstract Task MigrateAsync(string modelPath, ILogger logger, CancellationToken cancellationToken);

        /// <summary>Points a context at the database.</summary>
        public abstract void Configure(DbContextOptionsBuilder options, string connectionString);

        public static ModelDatabase For(TargetDatabaseResourceAnnotation target, CreateSigninTokenAnnotation? signin = null) =>
            target.TargetDatabaseResource is null
                ? new DataSourceModelDatabase(target)
                : new SqlServerModelDatabase(target, signin?.SqlExtender);
    }
}
