namespace EAVFramework.Conformance.Sources;

/// <summary>The place one app keeps its tables.</summary>
/// <param name="Schema">
/// The schema the manifest is migrated into. No two apps of a run share it: they may share a database, and the
/// framework caches what it knows about a table, by schema and name, for the whole process.
/// </param>
public sealed record TestDatabase(DataSource Source, string ConnectionString, string Schema);
