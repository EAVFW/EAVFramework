using EAVFramework.DataSources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Internal;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace EAVFramework
{


    public class DbSchemaAwareMigrationAssembly : MigrationsAssembly
    {
        private readonly DbContext _context;
        private readonly IEAVDataSource _dataSource;
        private EarlierOperations _earlier;


        // private readonly IReadOnlyDictionary<TypeInfo, Func<Migration>> _migrations = new Dictionary<TypeInfo, Func<Migration>>();
        // private readonly IReadOnlyDictionary<string, TypeInfo> _migrationsTypes = new Dictionary<string, TypeInfo>();
        protected MigrationsInfo migrations;
        public DbSchemaAwareMigrationAssembly(
            ICurrentDbContext currentContext,
              IDbContextOptions options, IMigrationsIdGenerator idGenerator,
              IDiagnosticsLogger<DbLoggerCategory.Migrations> logger)
          : base(currentContext, options, idGenerator, logger)
        {
            _context = currentContext.Context;
            _dataSource = options.GetDataSource();

            var dynamicContext = _context as IDynamicContext ?? throw new ArgumentNullException(nameof(_context), "Current Context is not IDynamicContext");


            // var migrations = dynamicContext.GetMigrations();
            // _migrations = migrations.ToDictionary(v => v.Value.GetType().GetTypeInfo(), v => v.Value);
            //            _migrationsTypes = dynamicContext.GetMigrations(); // migrations.ToDictionary(k => k.Key, v => v.Value.GetType().GetTypeInfo());


            //_migrations["Initial_Migration"] = typeof(DynamicMigration).GetTypeInfo();
            Load(dynamicContext);
        }

        public void Reset()
        {

            var dynamicContext = _context as IDynamicContext ?? throw new ArgumentNullException(nameof(_context), "Current Context is not IDynamicContext");

            Load(dynamicContext);
        }

        private void Load(IDynamicContext dynamicContext)
        {
            migrations = dynamicContext.GetMigrations();
            _earlier = new EarlierOperations(migrations.Types, CreateMigration);
        }

        public override IReadOnlyDictionary<string, TypeInfo> Migrations => migrations.Types;

        public override Migration CreateMigration(TypeInfo migrationClass,
              string activeProvider)
        {
            if (activeProvider == null)
                throw new ArgumentNullException(nameof(activeProvider));

            if (activeProvider != _dataSource.ProviderName)
                throw new InvalidOperationException(
                    $"The context uses the database provider '{activeProvider}', but its EAV data source is '{_dataSource.Name}'. " +
                    $"Choose the data source with its UseEAV… method, or with {nameof(DataSourceExtensions.UseEAVDataSource)}.");

            return CreateMigration(migrationClass, _earlier.Before(migrationClass));
        }

        private Migration CreateMigration(TypeInfo migrationClass, IEnumerable<MigrationOperation> earlier)
        {
            var migration = migrations.Factories[migrationClass]();
            migration.ActiveProvider = _dataSource.ProviderName;

            if (migration is DynamicMigration dynamicMigration)
                dynamicMigration.UseSchema(_dataSource.Schema, earlier);

            return migration;
        }
    }
}