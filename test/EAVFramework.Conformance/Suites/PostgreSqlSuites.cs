using EAVFramework.Conformance.Sources;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFramework.Conformance.Suites;

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlRecordTests() : RecordSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlRelatedRecordTests() : RelatedRecordSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlPolymorphicLookupTests() : PolymorphicLookupSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlInheritanceTests() : InheritanceSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlAttributeTypeTests() : AttributeTypeSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlDateTimeTests() : DateTimeSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlQueryTests() : QuerySuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlTextSearchTests() : TextSearchSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlValidationTests() : ValidationSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlConcurrencyTests() : ConcurrencySuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlPermissionTests() : PermissionSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlPluginTests() : PluginSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlTransactionTests() : TransactionSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlManifestUpgradeTests() : ManifestUpgradeSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlAttributeTypeChangeTests() : AttributeTypeChangeSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlSaveFailureTests() : SaveFailureSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlRetryTests() : RetrySuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlTelemetryTests() : TelemetrySuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlOptionsTests() : OptionsSuite(TestedSources.PostgreSql);

[TestClass, TestCategory("PostgreSql")]
public class PostgreSqlDatabaseHealthTests() : DatabaseHealthSuite(TestedSources.PostgreSql);
