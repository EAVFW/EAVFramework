using EAVFramework.Extensions.Aspire.Hosting.Publishing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    [TestClass]
    public class SqlServerModelDatabaseTests
    {
        [DataTestMethod]
        [DataRow("dbo", "TABLE_SCHEMA = 'dbo'", "from [dbo].__MigrationsHistory")]
        [DataRow("sales", "TABLE_SCHEMA = 'sales'", "from [sales].__MigrationsHistory")]
        [DataRow(null, "TABLE_SCHEMA = 'dbo'", "from [dbo].__MigrationsHistory")]
        public void MigrationsAreCountedInTheSchemaOfTheModel(string schema, string exists, string count)
        {
            var sql = SqlServerModelDatabase.CountMigrationsSql(schema);

            StringAssert.Contains(sql, exists);
            StringAssert.Contains(sql, count);
        }
    }
}
