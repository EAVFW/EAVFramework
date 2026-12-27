using EAVFramework.DataSources;
using EAVFramework.DataSources.SqlServer;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Internal;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Migrations.Operations.Builders;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using System.Threading;

namespace EAVFramework
{

    //https://stackoverflow.com/questions/27776761/ef-code-first-generic-entity-entitytypeconfiguration
    //https://stackoverflow.com/questions/26957519/ef-core-mapping-entitytypeconfiguration
    //https://github.com/dotnet/efcore/issues/21066
    //https://entityframeworkcore.com/knowledge-base/48060316/ef-core-2-0-dynamic-dbset

    //https://fahrigoktuna.medium.com/dynamic-unknown-types-for-database-operations-with-ef-core-1575302d1106





    [Serializable]
    public class DynamicEntity
    {
       
    }



    public class DynamicMigration : Migration
    {
       
      //  private readonly JToken model;
        private readonly IDynamicTable[] tables;
        private DataSourceSchema schema = SqlServerDataSource.Instance.Schema;
        private IEnumerable<MigrationOperation> earlier = Enumerable.Empty<MigrationOperation>();

        public DynamicMigration(JToken model, IDynamicTable[] tables)
        {
        //    this.model = model;
            this.tables = tables;
        }
        public DynamicMigration(MigrationDefinition migration, IDynamicTable[] tables)
        {
           
            this.tables = tables;
        }

        /// <summary>
        /// Generates the operations for a data source, given the operations of the migrations before this one.
        /// </summary>
        internal void UseSchema(DataSourceSchema schema, IEnumerable<MigrationOperation> earlier)
        {
            this.schema = schema;
            this.earlier = earlier;
        }

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var dynamicEntity in tables)
            {

               dynamicEntity.Up(migrationBuilder);
                 

            }

            schema.AdaptOperations(migrationBuilder.Operations, earlier);
        }

        protected override void BuildTargetModel(ModelBuilder modelBuilder) =>
            schema.BuildTargetModel(modelBuilder, earlier.Concat(UpOperations));


        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var dynamicEntity in tables.Reverse())
            {
                dynamicEntity.Down(migrationBuilder);

                //migrationBuilder.DropTable(
                //    name: dynamicEntity.Name);
            }

            schema.AdaptOperations(migrationBuilder.Operations, earlier.Concat(UpOperations));
        }
    }
}
