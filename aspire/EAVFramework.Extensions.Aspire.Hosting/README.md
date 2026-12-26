# EAVFramework.Extensions.Aspire.Hosting



```
using Aspire.Hosting;
using EAVFramework.Extensions.Aspire.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

var sqlserver = builder.AddSqlServer("MCAspireSQL");

var db = sqlserver.AddDatabase("MC");

var eavmodel = builder.AddEAVFWModel<Projects.MC_Models>("mc-model")
    .WithNetTopologySuite()
    .PublishTo(db);

var management = builder.AddProject<Projects.MC_Portal>("mc-admin");

management
    .WithEnvironment("EAVFW_JOBSERVER_DISABLED","true")
    .WithEnvironment("SubscriberQueue__Disabled","true")
    .WithReference(db, "ApplicationDB")
    .WaitForCompletion(eavmodel);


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
