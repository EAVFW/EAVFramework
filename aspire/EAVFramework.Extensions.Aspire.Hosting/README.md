# EAVFramework.Extensions.Aspire.Hosting

Runs an app made with EAVFramework in [Aspire](https://aspire.dev). It needs Aspire 17, so the AppHost must use .NET 10.

```
var builder = DistributedApplication.CreateBuilder(args);

builder.AddEAVFWApp<Projects.MyApp_Portal>("myapp-portal", "build-app", "http")
    .WithSqlServerDB()
    .WithEAVModel<Projects.MyApp_Models, DynamicContext, Identity, Signin>("myapp-model", email, userId, userName);

builder.Build().Run();
```


## Choosing the database

The method that adds the database decides the data source. Call it before `WithEAVModel`.

| Database | Package | Method |
|---|---|---|
| SQL Server | `EAVFramework.Extensions.Aspire.Hosting` | `WithSqlServerDB()` |
| PostgreSQL 18 | `EAVFramework.Extensions.Aspire.Hosting.PostgreSql` | `WithPostgreSqlDB()` |
| SQLite | `EAVFramework.Extensions.Aspire.Hosting.Sqlite` | `WithSqliteDB()` |

```
builder.AddEAVFWApp<Projects.MyApp_Portal>("myapp-portal", "build-app", "http")
    .WithPostgreSqlDB()
    .WithEAVModel<Projects.MyApp_Models, DynamicContext, Identity, Signin>("myapp-model", email, userId, userName);
```

Any other `IEAVDataSource` is connected with `WithEAVDatabase(database, dataSource)`.

The app must use the same data source in its `AddDbContext`.

SQL Server is migrated when the database is empty. The other sources are brought up to the latest manifest on every start.
