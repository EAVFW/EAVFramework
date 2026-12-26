using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using System.IO;

namespace EAVFramework.UnitTest.ManifestTests
{
    [TestClass]
    public class MappingStrategyTests : BaseManifestTests
    {
        [TestMethod]
        [DeploymentItem(@"ManifestTests/Specs/TablePerTypeToTablePerConcreteType.sql", "Specs")]
        public void TablePerTypeToTablePerConcreteTypeCopiesTheValuesOfTheBaseTable()
        {
            var (sql, _) = RunDBWithSchema("tests", Manifest("1.0.1", "TPC"), Manifest("1.0.0", "TPT"));

            MigrationAssert.AreEqual(File.ReadAllText(@"Specs/TablePerTypeToTablePerConcreteType.sql"), sql);
        }

        /// <summary>A Customer that derives from an abstract Party.</summary>
        internal static JToken Manifest(string version, string mappingStrategy) => JToken.Parse($$"""
            {
              "version": "{{version}}",
              "entities": {
                "Party": {
                  "schemaName": "Party", "logicalName": "party", "pluralName": "Parties", "collectionSchemaName": "Parties",
                  "abstract": true, "mappingStrategy": "{{mappingStrategy}}",
                  "attributes": {
                    "Id": { "schemaName": "Id", "logicalName": "id", "type": { "type": "guid" }, "isPrimaryKey": true },
                    "Name": { "schemaName": "Name", "logicalName": "name", "type": { "type": "string", "maxLength": 100 }, "isPrimaryField": true },
                    "Phone": { "schemaName": "Phone", "logicalName": "phone", "type": { "type": "string", "maxLength": 30, "required": true } }
                  }
                },
                "Customer": {
                  "schemaName": "Customer", "logicalName": "customer", "pluralName": "Customers", "collectionSchemaName": "Customers",
                  "{{mappingStrategy}}": "Party",
                  "attributes": {
                    "Id": { "schemaName": "Id", "logicalName": "id", "type": { "type": "guid" }, "isPrimaryKey": true },
                    "Level": { "schemaName": "Level", "logicalName": "level", "type": { "type": "integer" } }
                  }
                }
              }
            }
            """);
    }
}
