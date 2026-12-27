# EAVFramework.Extensions.Aspire.Hosting

Runs an app made with EAVFramework in [Aspire](https://aspire.dev). It needs Aspire 17, so the AppHost must use .NET 10.

```
var builder = DistributedApplication.CreateBuilder(args);

builder.AddEAVFWApp<Projects.MyApp_Portal>("myapp-portal", "build-app", "http")
    .WithSqlServerDB()
    .WithEAVModel<Projects.MyApp_Models, DynamicContext, Identity, Signin>("myapp-model", email, userId, userName)
    .WithTestUsers(builder.ReadTestUsers());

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


## When the tables cannot be made

The model resource, such as `myapp-model`, makes the tables when the app starts. When that fails, it ends as `Failed to start`,
and its log says why. An error from the database is tried again first, because the database may not be ready yet.

When a version of the model is new in the database, its complete manifest is copied to `obj/manifest.applied.g.json` in the
model project. The tool `eavfw` uses the copy to tell you what will change. Do not commit it.


## Buttons for the model

The model resource has two buttons in the dashboard:

| Button | What it does |
|---|---|
| Generate | Checks the model, and makes the complete manifest. |
| Begin a new version | Asks first. Then it keeps this version of the model and begins the next. |

Generate is the icon on the line of the model. Both are in the menu with three dots.

They run the command line tool `eavfw` in the folder of the model. The app needs the tool:

```
dotnet tool install eavfw
```

The answer opens when the tool is done. It is the same text as in a terminal, and it is also in the log of the model. New
tables and columns come the next time you start the app.

An app without a model resource can have the buttons on another resource. Give the folder that has `manifest.json`, relative to
the AppHost:

```
portal.WithEAVFWCommands("../../src/MyApp.Models");
```

The buttons are for people in the dashboard. An agent or a script runs the tool itself: `dotnet eavfw generate`.


## Test users

Test users are people you can sign in as during development. They are in one file next to the AppHost, `testusers.json`:

```json
[
  { "name": "Dev Example", "email": "dev@example.test", "jobTitle": "Developer", "roles": ["System Administrator"] },
  { "name": "Sam Example", "email": "sam@example.test", "jobTitle": "Seller", "roles": ["Sales"] }
]
```

| Property | |
|---|---|
| `name` | Required. The name shown in the app. |
| `email` | Required. The address the user signs in with. Each user has their own. |
| `jobTitle` | What the user does. Without it, `Test user`. |
| `roles` | The names of security roles in the app. Without it, the user has no roles. |

To add a user, add a line and start the app again. No code changes.

`ReadTestUsers()` reads the file and gives you the list. `WithTestUsers(users)` adds the users to the database, on SQL Server,
PostgreSQL and SQLite. Give the same list to a sign-in service that runs on your machine, so that the users can sign in there:

```
var users = builder.ReadTestUsers();

foreach (var user in users)
    tenant.AddUser(user.Email, user.Name, user.JobTitle, user.Roles);
```

What happens on each start:

- A user that is missing is added. A user with the same email is kept as it is, and upper and lower case do not matter.
- A user gets the roles that are missing. Roles are only added, never taken away.
- A user that you remove from the file stays in the database. Remove the user in the app, or start with a new database.
- A role that the app does not have is made, without permissions. The log of the model says so, and names the roles that the
  app had. Give the new role permissions in the app. If the name was a mistake, correct it in the file and delete the role
  in the app.
- A mistake in the file stops the start, with a message that says what to correct.

Test users are only for development. The list is empty and nothing is added when the AppHost publishes, or when its environment
is not `Development`.
