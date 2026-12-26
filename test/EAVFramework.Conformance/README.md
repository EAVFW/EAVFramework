# Conformance tests

What the framework does through its public surface: a manifest becomes a database, and records are created,
changed, queried and deleted over HTTP on a test server. The tests know nothing about the database. The same
tests run on every data source.

```sh
dotnet test test/EAVFramework.Conformance -f net10.0 --filter TestCategory=SqlServer
dotnet test test/EAVFramework.Conformance -f net10.0 --filter TestCategory=PostgreSql
dotnet test test/EAVFramework.Conformance -f net10.0 --filter TestCategory=Sqlite
```

SQL Server and PostgreSQL run in the Docker containers `eavds-mssql` and `eavds-pg`. They are started when they
are missing and left running for the next run. SQLite needs nothing.

The project is in the solution to be seen, but building or testing the solution leaves it out, and so does a release.
`.github/workflows/data-sources.yml` runs it on every data source and framework.

| Variable | Meaning |
| --- | --- |
| `EAV_CONFORMANCE_SQLSERVER`, `EAV_CONFORMANCE_POSTGRESQL` | Connection string of a server to use instead of the container. The user must be allowed to create databases. |
| `EAV_CONFORMANCE_REQUIRE` | Names of data sources, separated by commas, that must be there. Without it, the tests of a data source that cannot start are reported as skipped; `--logger "console;verbosity=detailed"` and a trx file show the reason. Set it in a build pipeline. The unit tests that need PostgreSQL follow it too. |

Each run has a database of its own and drops it at the end. Each test class has its own app and its own schema.

- **A new test** goes in a suite in `Suites/`. Suites share the manifest `Manifests/conformance.json`; use `Unique(...)`
  for texts a query must find.
- **A new suite** is an abstract class that derives from `ConformanceSuite`, plus one line in each `Suites/<source>Suites.cs`.
- **A real difference** between data sources is a property of `DataSource`, used in a test, and a row in
  `docs/data-sources.md`. Do not leave a test out for one source.
- **A new data source** is a subclass of `DataSource` or `ServerDataSource`, a property in `TestedSources` and a
  `Suites/<source>Suites.cs`.
