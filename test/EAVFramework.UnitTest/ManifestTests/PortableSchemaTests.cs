using EAVFramework.DataSources;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>What PostgreSQL and SQLite make of single operations that are written for SQL Server.</summary>
    [TestClass]
    public class PortableSchemaTests
    {
        [TestMethod]
        public void LongNamesStayDifferentInPostgreSql()
        {
            var start = new string('x', 70);

            var names = Adapt("PostgreSql", CreateTable("Orders"), CreateIndex($"{start}One"), CreateIndex($"{start}Two"))
                .OfType<CreateIndexOperation>().Select(index => index.Name).ToArray();

            Assert.AreNotEqual(names[0], names[1]);
            Assert.IsTrue(names.All(name => Encoding.UTF8.GetByteCount(name) == 63));
        }

        [TestMethod]
        public void ALongNameIsCutBetweenCharacters()
        {
            var name = Adapt("PostgreSql", CreateTable("Orders"), CreateIndex(new string('æ', 60)))
                .OfType<CreateIndexOperation>().Single().Name;

            // "IX_Orders_" leaves room for 22 characters of 2 bytes each.
            StringAssert.StartsWith(name, $"IX_Orders_{new string('æ', 22)}_");
            Assert.AreEqual(63, Encoding.UTF8.GetByteCount(name));
        }

        [TestMethod]
        public void AForeignKeyIsDroppedByTheNameItWasCreatedWith()
        {
            var name = $"FK_{new string('x', 70)}";
            var earlier = Adapt("PostgreSql", CreateTable("Orders"),
                new AddForeignKeyOperation { Name = name, Schema = "dbo", Table = "Orders", Columns = new[] { "ParentId" }, PrincipalTable = "Orders" });

            var drop = Adapt("PostgreSql", earlier, new DropForeignKeyOperation { Name = name, Schema = "dbo", Table = "Orders" });

            Assert.AreEqual(earlier.OfType<AddForeignKeyOperation>().Single().Name, drop.OfType<DropForeignKeyOperation>().Single().Name);
        }

        [DataTestMethod]
        [DataRow("IX_Name", "IX_Orders_Name")]
        [DataRow("External Id", "IX_Orders_External Id")]
        [DataRow("IX_Orders_Name", "IX_Orders_Name")]
        [DataRow("UQ_Orders_Name", "IX_Orders_UQ_Orders_Name")]
        [DataRow("UQ_OrdersArchive", "IX_Orders_UQ_OrdersArchive")]
        [DataRow("IX_OrdersArchive_Name", "IX_Orders_OrdersArchive_Name")]
        public void TheNameOfAnIndexHasTheNameOfItsTable(string name, string expected)
        {
            foreach (var source in new[] { "PostgreSql", "Sqlite" })
                Assert.AreEqual(expected, Adapt(source, CreateTable("Orders"), CreateIndex(name)).OfType<CreateIndexOperation>().Single().Name);
        }

        [TestMethod]
        public void TwoIndexesWithTheSameNameAreRefused()
        {
            foreach (var source in new[] { "PostgreSql", "Sqlite" })
            {
                AssertRefused(source, "The index 'B_C' of 'A' becomes 'IX_A_B_C', but an index of 'A_B' has that name",
                    CreateTable("A"), CreateTable("A_B"), CreateIndex("C", "A_B"), CreateIndex("B_C", "A"));
                AssertRefused(source, "The index 'IX_Name' of 'Orders' becomes 'IX_Orders_Name', but an index of 'Orders' has that name",
                    CreateTable("Orders"), CreateIndex("Name"), CreateIndex("IX_Name"));
            }
        }

        [TestMethod]
        public void AnIndexWithTheNameOfATableIsRefused()
        {
            foreach (var source in new[] { "PostgreSql", "Sqlite" })
            {
                AssertRefused(source, "The index 'Name' of 'Orders' becomes 'IX_Orders_Name', but a table has that name",
                    CreateTable("IX_Orders_Name"), CreateTable("Orders"), CreateIndex("Name"));
                AssertRefused(source, "The table 'IX_Orders_Name' cannot be created, because an index of 'Orders' has that name",
                    CreateTable("Orders"), CreateIndex("Name"), CreateTable("IX_Orders_Name"));
            }
        }

        [TestMethod]
        public void ATableWithTheNameOfAnEarlierIndexIsRefused()
        {
            foreach (var source in new[] { "PostgreSql", "Sqlite" })
            {
                var earlier = Adapt(source, CreateTable("Orders"), CreateIndex("Name"));
                Assert.ThrowsException<NotSupportedException>(() => Adapt(source, earlier, CreateTable("IX_Orders_Name")));
            }
        }

        [TestMethod]
        public void OnlySqliteRefusesIndexesThatDifferInCase()
        {
            var operations = () => new MigrationOperation[] { CreateTable("Orders"), CreateIndex("Code"), CreateIndex("CODE") };

            AssertRefused("Sqlite", "The index 'CODE' of 'Orders' becomes 'IX_Orders_CODE', but an index of 'Orders' has that name", operations());
            Adapt("PostgreSql", operations());
        }

        [TestMethod]
        public void OnlyPostgreSqlKeepsTheIndexesOfTwoSchemasApart()
        {
            var operations = () => new MigrationOperation[]
            {
                CreateTable("A", "dbo"), CreateTable("A_B", "sales"), CreateIndex("B_C", "A", "dbo"), CreateIndex("C", "A_B", "sales")
            };

            AssertRefused("Sqlite", "The index 'C' of 'A_B' becomes 'IX_A_B_C', but an index of 'A' has that name", operations());
            Adapt("PostgreSql", operations());
        }

        [TestMethod]
        public void PostgreSqlRefusesNamesItWouldCut()
        {
            var name = $"{new string('x', 61)}æø";

            foreach (var operations in new[]
            {
                new MigrationOperation[] { CreateTable(name) },
                new MigrationOperation[] { CreateTable("Orders", name) },
                new MigrationOperation[] { CreateTable("Orders", "dbo", Column(name, typeof(string), null)) },
                new MigrationOperation[] { CreateTable("Orders"), new AddColumnOperation { Name = name, Table = "Orders", Schema = "dbo", ClrType = typeof(int) } }
            })
            {
                var error = Assert.ThrowsException<NotSupportedException>(() => Adapt("PostgreSql", operations));

                StringAssert.Contains(error.Message, $"'{name}'");
                StringAssert.Contains(error.Message, "63 bytes");
            }

            Adapt("PostgreSql", CreateTable(new string('x', 63)));
            Adapt("Sqlite", CreateTable(name));
        }

        [TestMethod]
        public void PostgreSqlGetsEverySchemaOnce()
        {
            var first = Adapt("PostgreSql", CreateTable("Orders", "dbo"), CreateTable("Lines", "sales"), CreateTable("Items", "sales"));
            var second = Adapt("PostgreSql", first, CreateTable("Taxes", "sales"), CreateTable("Files", "archive"));

            CollectionAssert.AreEqual(new[] { "dbo", "sales" }, first.OfType<EnsureSchemaOperation>().Select(schema => schema.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "archive" }, second.OfType<EnsureSchemaOperation>().Select(schema => schema.Name).ToArray());
        }

        [TestMethod]
        public void SqliteRefusesTwoTablesWithTheSameName()
        {
            var earlier = Adapt("Sqlite", CreateTable("Orders", "dbo"));

            var error = Assert.ThrowsException<NotSupportedException>(() => Adapt("Sqlite", earlier, CreateTable("orders", "sales")));

            StringAssert.Contains(error.Message, "'orders' in the schema 'sales'");
        }

        [DataTestMethod]
        [DataRow("varchar(20)", 20, null, null)]
        [DataRow("nvarchar(max)", null, null, null)]
        [DataRow("DECIMAL(12, 3)", null, 12, 3)]
        [DataRow("money", null, 19, 4)]
        public void AKnownSqlServerTypeOnlyGivesItsSize(string type, int? length, int? precision, int? scale)
        {
            foreach (var source in new[] { "PostgreSql", "Sqlite" })
            {
                var column = Column("Value", typeof(string), type);
                Adapt(source, CreateTable("Orders", "dbo", column));

                Assert.IsNull(column.ColumnType);
                Assert.AreEqual((length, precision, scale), (column.MaxLength, column.Precision, column.Scale));
            }
        }

        [DataTestMethod]
        [DataRow(typeof(string), "geography")]
        [DataRow(typeof(string), "xml")]
        [DataRow(typeof(NetTopologySuite.Geometries.Point), null)]
        public void ATypeWithoutACounterpartIsRefusedByName(Type clrType, string type)
        {
            foreach (var source in new[] { "PostgreSql", "Sqlite" })
            {
                var error = Assert.ThrowsException<NotSupportedException>(
                    () => Adapt(source, CreateTable("Orders", "dbo", Column("Place", clrType, type))));

                StringAssert.Contains(error.Message, "'Place' of 'Orders'");
            }
        }

        private static void AssertRefused(string source, string message, params MigrationOperation[] operations) =>
            StringAssert.Contains(Assert.ThrowsException<NotSupportedException>(() => Adapt(source, operations)).Message, message);

        private static List<MigrationOperation> Adapt(string source, params MigrationOperation[] operations) =>
            Adapt(source, new List<MigrationOperation>(), operations);

        private static List<MigrationOperation> Adapt(string source, List<MigrationOperation> earlier, params MigrationOperation[] operations)
        {
            var adapted = operations.ToList();
            ManifestContext.Source(source).Schema.AdaptOperations(adapted, earlier);
            return adapted;
        }

        private static CreateTableOperation CreateTable(string name, string schema = "dbo", params AddColumnOperation[] columns)
        {
            var table = new CreateTableOperation { Name = name, Schema = schema };
            foreach (var column in columns)
            {
                column.Table = name;
                table.Columns.Add(column);
            }

            return table;
        }

        private static AddColumnOperation Column(string name, Type clrType, string type) =>
            new() { Name = name, ClrType = clrType, ColumnType = type };

        private static CreateIndexOperation CreateIndex(string name, string table = "Orders", string schema = "dbo") =>
            new() { Name = name, Schema = schema, Table = table, Columns = new[] { "Name" } };
    }
}

namespace NetTopologySuite.Geometries
{
    /// <summary>Stands in for the type of a point attribute, so that the tests do not need the package.</summary>
    public class Point
    {
    }
}
