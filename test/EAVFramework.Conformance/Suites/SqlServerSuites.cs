using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

[TestClass, TestCategory("SqlServer")]
public class SqlServerRecordTests() : RecordSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerRelatedRecordTests() : RelatedRecordSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerPolymorphicLookupTests() : PolymorphicLookupSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerInheritanceTests() : InheritanceSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerAttributeTypeTests() : AttributeTypeSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerDateTimeTests() : DateTimeSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerQueryTests() : QuerySuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerTextSearchTests() : TextSearchSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerValidationTests() : ValidationSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerConcurrencyTests() : ConcurrencySuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerPermissionTests() : PermissionSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerPluginTests() : PluginSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerTransactionTests() : TransactionSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerManifestUpgradeTests() : ManifestUpgradeSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerAttributeTypeChangeTests() : AttributeTypeChangeSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerSaveFailureTests() : SaveFailureSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerRetryTests() : RetrySuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerTelemetryTests() : TelemetrySuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerOptionsTests() : OptionsSuite(TestedSources.SqlServer);

[TestClass, TestCategory("SqlServer")]
public class SqlServerDatabaseHealthTests() : DatabaseHealthSuite(TestedSources.SqlServer);
