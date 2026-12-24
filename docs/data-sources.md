# Data sources

An app keeps its records in SQL Server, PostgreSQL or SQLite. The manifest, the endpoints, the plugins and the
OData queries are the same. SQL Server is part of EAVFramework; the others are packages of their own, so an app
takes only the driver it uses.

| Data source | Package | In the options of the context |
| --- | --- | --- |
| SQL Server | `EAVFramework` | nothing, or `UseSqlServer(…)` as before |
| PostgreSQL 18 or later | `EAVFramework.PostgreSql` | `options.UseEAVPostgreSql(connectionString, schema)` |
| SQLite | `EAVFramework.Sqlite` | `options.UseEAVSqlite(connectionString, schema)` |

```csharp
services.AddDbContext<DynamicContext>(options => options.UseEAVPostgreSql(connectionString, "app"));
```

Both take an action with further settings of the Entity Framework provider, and
`EAVFrameworkBuilder.WithDBContext` takes a `PostgreSqlDataSource` or `SqliteDataSource`. Do not call
`UseInternalServiceProvider` on such a context: the container of the app has the services of SQL Server.

## How to choose

- **An app that runs on SQL Server today** stays there. What works today works in the same way, and one thing is new:
  a filter with `datediffsecond` works, see [Moments in filters](#moments-in-filters). Moving records between data
  sources is not something the framework does.
- **SQL Server** or **PostgreSQL** for an app with many users who write at the same time. On PostgreSQL the version
  must be 18 or later, unless the app can live with searches that tell `a` from `A`.
- **SQLite** for an app on one server, a demo, a test or a tool on somebody's own machine. It is a file: there is no
  server to run, one save at a time, and a backup is a copy made with the tools of SQLite.

The same choice is made in these places:

| Where | SQL Server | PostgreSQL | SQLite |
| --- | --- | --- | --- |
| Aspire, before `WithEAVModel` | `WithSqlServerDB()` | `WithPostgreSqlDB()` | `WithSqliteDB()` |
| Package for Aspire, after `EAVFramework.Extensions.Aspire.Hosting` | | `.PostgreSql` | `.Sqlite` |
| A new app, `dotnet new eavfw` | | `--dataSource postgresql` | `--dataSource sqlite` |
| Scripts, `eavfw-manifest sql` | | `--data-source PostgreSql` | `--data-source Sqlite` |
| Connection strings of an app | as before | as in Npgsql | `Data Source=app.db` |

## What differs

The conformance tests in `test/EAVFramework.Conformance` ask all three for the same answers. These are the
differences they found. Each row is a property of `DataSource` there, and a test fails when the row is no longer true.

| | SQL Server | PostgreSQL | SQLite | Property |
| --- | --- | --- | --- | --- |
| Smallest step of a moment or a time | 100 ns | 1 µs | 100 ns | `SmallestTimeStep` |
| Text is compared without regard to case | in all alphabets | in all alphabets | in a to z; `Æ` and `æ` differ | `IgnoresCaseInAllAlphabets` |
| `é` is sorted | with `e` | with `e` | after `z` | `SortsAccentsAfterZ` |
| `'a'` equals `'a '` | yes | no | no | `IgnoresSpacesAtTheEnd` |
| Spaces after the length of a text | are cut | are refused | are refused | `CutsSpacesThatDoNotFit` |
| `straße` equals `strasse`, and `kær` equals `kaer` | yes | no | no | `SpellsLettersOut` |
| `tolower(name) eq 'ANN'` finds `Ann` | yes | yes | no; write the text in the case of the function | `IgnoresCaseOfResults` |
| `length` of an emoji | 2 | 1 | 1 | `CountsEmojiAsTwo` |
| A text with the character 0 | is kept | is refused | is kept | `KeepsTheZeroCharacter` |
| `cast(stock,Edm.Decimal) eq 10` finds a whole number | yes | yes | no; compare the whole number itself | `FindsAWholeNumberAsADecimal` |
| A decimal with a `scale` above 4 in the manifest | is rounded to 4 decimals | keeps them all | keeps them all | `KeepsMoreThanFourDecimals` |
| The decimal 1.5 in an answer | `1.5000` | `1.5000` | `1.5` | `WritesAllDecimals` |
| Order of ids | by their last bytes | as they are written | as they are written | `SortsIdsAsText` |
| SQL outside a save renews the row version | yes | no | no | `RenewsRowVersionsItself` |
| Two saves at the same time | both write | both write | the second waits for the first | `HasManyWriters` |
| `datediffsecond` over more than 68 years | fails | works | works | `CountsSecondsIn32Bits` |
| `datediffsecond(…)` compared with a number | needs a cast | with or without | with or without | `NeedsACastToCompareSeconds` |
| `integer add 1` above 32 bits, or `number div 0`, in a filter | fails | fails | works; a division by zero has no value | `FailsWhenItCannotCount` |
| `moment add duration'PT1H'`, or `moment sub` another moment, in a filter | fails | works | fails | `CountsWithMoments` |
| The number -0.0 is read as | `-0.0` | `-0.0` | `0.0` | `KeepsMinusZero` |
| Sort by a decimal; minimum and maximum of decimals | works | works | works on .NET 10; fails on .NET 8 and 9 | `SortsDecimals` |
| `$top` or `$skip` in an `$expand` inside another one that has them | works | works | fails | `TakesFirstRecordsOnTwoLevels` |
| An attribute gets another type | between any types that SQL Server converts | between the types named below | between the types named below | `ConvertsAnyType` |
| A number becomes a decimal | rounded by its exact value | rounded by its exact value | rounded by its first 15 digits | `RoundsTheExactNumber` |
| A text without hyphens, like `6f9619ff8b86…`, becomes an id | stops the upgrade | works | stops the upgrade | `ConvertsIdsWithoutHyphens` |
| A text in braces, like `{6f9619ff-8b86-…}`, becomes an id | works | works | stops the upgrade | `ConvertsIdsInBraces` |
| A text with more after the 36 characters of an id becomes an id | the rest is cut | stops the upgrade | stops the upgrade | `CutsAfterAnId` |
| A text with spaces after its new, shorter length | they are cut | they are cut | stops the upgrade | `CutsSpacesWhenATextGetsShorter` |
| Sum and average of decimals | works | works | works on .NET 9 and 10; fails on .NET 8 | `SumsDecimals` |

A number is seldom exactly what is written: 0.00015 is a little less. As a decimal with 4 decimals it becomes 0.0001 in
SQL Server and PostgreSQL. In SQLite a number close to the middle can become the decimal above or below, which also
depends on the version of SQLite, and digits after the 15th are lost.

Also different, without a test: a filter that divides a decimal by zero fails on SQL Server and PostgreSQL, and on
SQLite with .NET 8, but has no value on SQLite with .NET 10; signs like `-`, `_` and `#` are sorted in an order that
each source has for itself, and an attribute with the type `money` has the range of a decimal of 19 digits on
PostgreSQL and SQLite.

The columns for SQL Server and PostgreSQL describe the default collation of the server image and the collation of
the framework. A database with another collation has the rules of that collation.

What SQLite does with decimals follows the version of Entity Framework, and so the version of .NET. An older version
throws a `NotSupportedException`. Filters on decimals work in all versions.

## Upgrades and scripts

An app brings its tables up to the latest manifest itself, on every data source. Of the following, only what says so
has a test.

- **An upgrade that fails** changes nothing in PostgreSQL, where the script is one command. In SQL Server it is not one
  transaction, so what was done before the error stays. In SQLite every version of the manifest is one transaction, and
  the next start goes on where the last one stopped. Tested for SQLite, at every command of an upgrade.
- **Apps that start together** on PostgreSQL or SQLite wait for each other, and one of them migrates. In SQLite the lock
  is an open file beside the database, `app.db-migration`. It is free as soon as the app that has it stops, also when it
  is killed. The empty file stays there; do not delete it while an app runs. An app that waits logs that it does, and on
  PostgreSQL for which other one. All are tested. This holds for `EAVDBContext.MigrateAsync()`,
  which an app calls when it starts. `Database.Migrate()` of Entity Framework goes past it: use it with one
  app at a time.
- **Time.** A migration of PostgreSQL has no time limit, unless the app sets one: `CommandTimeout` in the settings of the
  context, or `Command Timeout` in the connection string. The limit then counts for the whole migration, and for the time
  it waits for another app. This is tested. SQLite has no time limit; an app that saves can hold a migration up for the
  30 seconds, or `Default Timeout` in the connection string, that every write waits. SQL Server has the limit of its driver.
- **A script to run by hand** goes from any earlier version to the latest on SQL Server and PostgreSQL. SQLite has no
  conditions in a script, so the one for SQLite is for an empty database only.
- **Another type for an attribute.** On PostgreSQL and SQLite the values of these become what SQL Server makes of them,
  with the differences in the table above:
  a whole number to a decimal, a number, a text or a yes/no; a decimal to a whole number (2.9 becomes 2), a number or a
  text; a number to a whole number or a decimal; a yes/no to a whole number or a text; an id to a text, and a text to an
  id. A value that does not fit, like a text longer than the new length, stops the upgrade. Any other change is refused by
  name before anything is changed, also for an empty table: add an attribute with the new type instead. All are tested.
- **Names.** PostgreSQL has names of at most 63 bytes. The framework shortens the longer names of keys and indexes and
  gives them a number that keeps them apart. A longer name of a schema, a table or a column is refused by name before
  anything is changed. On PostgreSQL and SQLite an index has the name of its table in its name, `IX_Orders_Name`, and
  shares its names with the tables. Two indexes with the same name, or an index with the name of a table, are refused by
  name before anything is changed. It happens to the keys `Name` and `IX_Name` of one entity, to the key `B_C` of `A`
  and the key `C` of `A_B`, and in SQLite to names that differ only in case. Give one of them another name in the
  manifest. All are tested.
- **Schemas.** SQLite has none: the schema is left out, and two tables with the same name in two schemas are refused.
  The refusal is tested. The number of a migration has the schema in it on all three.
- **SQL in a manifest**, like `defaultValueSql`, goes to the database as it is written. A type in `sql.type` is
  translated when it is a common type of SQL Server, and refused by name when it is not. The refusal is tested.
  Do not write a `SELECT` before other commands for SQLite: its driver does not report an error in a command that comes
  after one that gives rows.
- **Rights.** An app on PostgreSQL with nothing to migrate needs only the rights to read and write rows, so another role
  can migrate. In SQLite the app must be able to write the file of the lock on every start. Both are tested.
- **Points** (`point`) work on SQL Server only, and are refused by name elsewhere. The refusal is tested.
- **The first administrator** is added by the permission script. On SQL Server it is when the group of administrators
  is not there; on the others when the group has no members.
- **Aspire** migrates SQL Server when the database is empty, and the others on every start. With
  `WithSqlServerDB(upgradeOnStart: true)` it does so on SQL Server too.

## Text in PostgreSQL

The first migration creates the collation `eav_ci` when it is not there, and all text columns have it. The role of the
app needs the right to create it in the schema `public`, or an administrator creates it in the database before the app
starts:

```sql
CREATE COLLATION public.eav_ci (provider = icu, locale = 'und-u-ks-level2', deterministic = false);
```

The app then needs no rights in `public`, and `CREATE` on the database for a schema of its own. This is tested.

Filters with `startswith` and `endswith` need PostgreSQL 18 with such a collation; the migration says so on an older
server. `contains` and `indexof` compare the lower case of both texts character by character, which is fast in long texts
and in large tables. A letter with an accent that is written as two characters is then not the same as the one that is
written as one. `ILIKE` and regular expressions do not work on these columns.

`UseEAVPostgreSql(connectionString, schema, caseInsensitive: false)` leaves the collation out, and keeps upper and
lower case apart. Choose before the first migration: it is a property of the columns. Say the same to what else creates
the tables: `WithPostgreSqlDB(caseInsensitive: false)` in Aspire, and `--case-sensitive` for `eavfw-manifest sql`.

## Row versions and limits

SQL Server gives a record its row version, refuses a text that is too long and a time outside the day, and rounds a
decimal to its scale. For the other sources the framework does this when a context saves. `ExecuteUpdate`,
`ExecuteDelete` and SQL of your own go past it: give the record a new row version yourself, and mind the length of texts.

## The first and the last moment in PostgreSQL

`0001-01-01` and the last moment of the year 9999 are ordinary moments, with a year, in all three. The driver of
PostgreSQL would write them as `infinity`; the framework writes them as what they are. Other values, and what the app
does with Npgsql itself, are left to the driver.

## Moments in filters

`datediffsecond(start,end)` counts how often the clock passes a whole second. This form works on all sources:

```
$filter=cast(datediffsecond(createdon,now()),Edm.Decimal) lt 300
```

## When the database refuses a save

The exception of Entity Framework goes on to the app, as it always did. With

```csharp
services.Configure<EAVFrameworkOptions>(options => options.Endpoints.AnswerSaveFailures = true);
```

the endpoints answer with status 409 and `{ "errors": [ { "code": … } ] }`, with the same code on every source:

| Code | Reason |
| --- | --- |
| `err-duplicate-key` | another record has the value of a key, or the id |
| `err-foreign-key` | a lookup points to a record that is not there, or the record is still in use |
| `err-conflict` | somebody else changed the record, or a transaction had to give way to another |

Server code gets the same reason from `context.GetDataSource().Runtime.Classify(exception)`.

## Transactions and retries

A save and its plugins are one transaction. Its isolation level is read uncommitted in SQL Server, which PostgreSQL
runs as read committed. In SQLite the transaction takes the one place there is to write when it starts, so a plugin
that saves through a **second** context waits until it times out. Use the context the plugin is given.

Retries are off unless the app turns them on, with `EnableRetryOnFailure` in the settings of SQL Server or
PostgreSQL; the provider of SQLite has none. Then queries and connecting are retried. A save is not, because its
plugins would run twice: the caller gets the exception. A transaction that server code starts itself must run inside
`Database.CreateExecutionStrategy()`.

## Telemetry

All SQL of a request goes through Entity Framework, which reports it in the same way for every source. Use the
instrumentation of Entity Framework for OpenTelemetry. Migrations of SQL Server and PostgreSQL run directly on the
connection, and are seen by the instrumentation of the driver only.

## Sorting and indexes in PostgreSQL

A record without a value is sorted first, as in SQL Server. PostgreSQL writes that as `NULLS FIRST`, and an ordinary
index is in the opposite order. When a large table is sorted by a column that may be empty, give that column an
index with `NULLS FIRST`.

## How to add a data source

A data source is a package with four small classes. `providers/EAVFramework.Sqlite` is the example to follow.

1. **The package** refers to `EAVFramework` and the Entity Framework provider, with one major version of the provider
   for each version of .NET, like `[8.0.11,9.0.0)`: a class that derives from one of the provider fits only that one.
2. **`IEAVDataSource`** has the name, the name of the provider, and the two classes below. Make it a `record`: Entity
   Framework compares the sources of two contexts, and builds everything again when they are not equal.
3. **A schema** derives from `PortableSchema`, which rewrites the migrations so that the provider chooses the types.
   It gives the SQL for a new id and for the name of a table, and converts the values of an attribute that gets another
   type. Override `SupportsSchemas` when it has no schemas, `LimitName` when names are short, `NameComparison` when
   names that differ only in case are the same, `BuildTargetModel` when the provider needs the whole table to change a
   column, and `SplitScript` when a script cannot be sent as one command.
4. **A runtime** derives from `PortableRuntime`, which sets row versions and checks lengths and decimals. It maps the
   error codes of the driver to a `SaveFailure`, and adds a `PortableTranslator` with the SQL of `datediffsecond`,
   `contains` and `indexof`.
5. **An extension method** `UseEAV…` calls the method of the provider and then `UseEAVDataSource`.
6. **The tests** decide when it is done. Follow the last lines of `test/EAVFramework.Conformance/README.md`, and add the
   source to `.github/workflows/data-sources.yml`. A difference that cannot be removed becomes a property and a row above.
7. **Aspire** needs a method that adds the database and calls `WithEAVDatabase(database, dataSource, schema)`.

No other code asks which database is in use. When a new source needs something the two classes cannot say, give
`DataSourceSchema` or `DataSourceRuntime` a new virtual member with the behaviour of today as its default.
