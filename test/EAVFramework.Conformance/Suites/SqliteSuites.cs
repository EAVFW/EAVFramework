using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

[TestClass, TestCategory("Sqlite")]
public class SqliteRecordTests() : RecordSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteRelatedRecordTests() : RelatedRecordSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqlitePolymorphicLookupTests() : PolymorphicLookupSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteInheritanceTests() : InheritanceSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteAttributeTypeTests() : AttributeTypeSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteDateTimeTests() : DateTimeSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteQueryTests() : QuerySuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteTextSearchTests() : TextSearchSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteValidationTests() : ValidationSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteConcurrencyTests() : ConcurrencySuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqlitePermissionTests() : PermissionSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqlitePluginTests() : PluginSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteTransactionTests() : TransactionSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteManifestUpgradeTests() : ManifestUpgradeSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteAttributeTypeChangeTests() : AttributeTypeChangeSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteSaveFailureTests() : SaveFailureSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteRetryTests() : RetrySuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteTelemetryTests() : TelemetrySuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteOptionsTests() : OptionsSuite(TestedSources.Sqlite);

[TestClass, TestCategory("Sqlite")]
public class SqliteDatabaseHealthTests() : DatabaseHealthSuite(TestedSources.Sqlite);
