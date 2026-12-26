using EAVFW.Extensions.Manifest.SDK;
using EAVFramework.Shared.V2;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>What the SDK makes of a manifest as it is written by hand.</summary>
    [TestClass]
    public class ManifestEnricherTests
    {
        [TestMethod]
        public async Task ALookupToAnUnknownEntityIsNamed()
        {
            var manifest = Manifest(new JObject { ["Foo"] = Lookup("Nope") });

            var error = await Assert.ThrowsExceptionAsync<ManifestException>(() => EnrichAsync(manifest));

            Assert.AreEqual("The attribute 'Foo' of the entity 'Widget' is a lookup to 'Nope', but there is no entity 'Nope'.", error.Message);
        }

        [TestMethod]
        public async Task ALookupToAnEntityWithoutAPrimaryFieldIsNamed()
        {
            var manifest = Manifest(new JObject { ["Foo"] = Lookup("Plain") });
            manifest["entities"]["Plain"] = new JObject { ["pluralName"] = "Plains", ["attributes"] = new JObject() };

            var error = await Assert.ThrowsExceptionAsync<ManifestException>(() => EnrichAsync(manifest));

            StringAssert.StartsWith(error.Message,
                "The attribute 'Foo' of the entity 'Widget' is a lookup to 'Plain', but the entity 'Plain' has no primary field.");
        }

        [DataTestMethod]
        [DataRow("choice", "$.properties.color.type.enum")]
        [DataRow("choices", "$.properties.color.type.items.enum")]
        public async Task TheJsonSchemaHasTheValuesOfOptionsWrittenAsObjects(string type, string path)
        {
            var manifest = Manifest(new JObject
            {
                ["Color"] = new JObject
                {
                    ["type"] = new JObject
                    {
                        ["type"] = type,
                        ["name"] = "ColorOptions",
                        ["options"] = new JObject { ["Red"] = 1, ["Blue"] = new JObject { ["text"] = "Blue", ["value"] = 2 } }
                    }
                }
            });

            await EnrichAsync(manifest);

            var schema = JObject.Parse(File.ReadAllText(Path.Combine("obj", "models", "widget.spec.g.json")));
            CollectionAssert.AreEqual(new[] { 1, 2 }, schema.SelectToken(path)?.Values<int>().ToArray(), schema.ToString());
        }

        [DataTestMethod]
        [DataRow(null, false)]
        [DataRow(false, false)]
        [DataRow(true, true)]
        public void AnEntityIsAbstractOnlyWhenTheManifestSaysTrue(bool? value, bool expected)
        {
            var manifest = ManifestContext.ReadManifest("upgrade-1.json");
            var entity = manifest["entities"]["Order"];
            if (value is not null)
                entity["abstract"] = value;

            using var context = ManifestContext.Create(ManifestContext.Source("Sqlite"), null, manifest);
            var type = context.EnsureModelCreated().EntityDTOs[(string)entity["collectionSchemaName"]];

            Assert.AreEqual(expected, type.IsAbstract);
        }

        private static JObject Lookup(string entity) =>
            new() { ["type"] = new JObject { ["type"] = "lookup", ["referenceType"] = entity } };

        private static JObject Manifest(JObject attributes)
        {
            attributes["Name"] = new JObject { ["isPrimaryField"] = true };
            return new JObject
            {
                ["entities"] = new JObject { ["Widget"] = new JObject { ["pluralName"] = "Widgets", ["attributes"] = attributes } }
            };
        }

        private static async Task EnrichAsync(JObject manifest)
        {
            using var services = new ServiceCollection().AddLogging().AddManifestSDK<SQLClientParameterGenerator>().BuildServiceProvider();
            using var _ = await services.GetRequiredService<IManifestEnricher>().LoadJsonDocumentAsync(manifest, "", NullLogger.Instance);
        }
    }
}
