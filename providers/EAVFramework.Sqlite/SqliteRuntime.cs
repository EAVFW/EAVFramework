using EAVFramework.DataSources.Portable;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Data;
using System.Data.Common;

namespace EAVFramework.DataSources.Sqlite
{
    internal sealed class SqliteRuntime : PortableRuntime
    {
        // Result codes of SQLite, https://www.sqlite.org/rescode.html
        private const int Busy = 5;
        private const int Locked = 6;
        private const int ForeignKeyConstraint = 787;
        private const int PrimaryKeyConstraint = 1555;
        private const int TriggerConstraint = 1811;
        private const int UniqueConstraint = 2067;

        /// <summary>
        /// Waits for the one place there is to write before the save reads anything. SQLite refuses a transaction
        /// that reads first and wants to write after somebody else did.
        /// </summary>
        public override IsolationLevel SaveIsolation => IsolationLevel.Serializable;

        public override void ConfigureServices(IServiceCollection services) =>
            services.AddScoped<IMethodCallTranslatorPlugin, SqliteTranslator>();

        protected override void AdaptProperty(IMutableProperty property)
        {
            base.AdaptProperty(property);

            // Kept as a number of ticks, because EF Core cannot compare a time that is kept as text.
            if (property.ClrType == typeof(TimeSpan) || property.ClrType == typeof(TimeSpan?))
                property.SetValueConverter(new TimeSpanToTicksConverter());
        }

        protected override SaveFailure ClassifyDatabaseError(DbException exception)
        {
            if (exception is not SqliteException sqlite)
                return SaveFailure.Other;

            return sqlite.SqliteExtendedErrorCode switch
            {
                UniqueConstraint or PrimaryKeyConstraint => SaveFailure.DuplicateKey,
                ForeignKeyConstraint => SaveFailure.ForeignKey,

                // A foreign key with ON DELETE RESTRICT is a trigger of SQLite's own; only the text tells it from others.
                TriggerConstraint when sqlite.Message.Contains("FOREIGN KEY constraint failed", StringComparison.Ordinal) => SaveFailure.ForeignKey,
                _ => sqlite.SqliteErrorCode is Busy or Locked ? SaveFailure.Conflict : SaveFailure.Other
            };
        }
    }
}
