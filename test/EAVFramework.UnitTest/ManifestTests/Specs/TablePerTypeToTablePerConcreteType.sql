IF OBJECT_ID(N'[tests].[__MigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'tests') IS NULL EXEC(N'CREATE SCHEMA [tests];');
    CREATE TABLE [tests].[__MigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___MigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [tests].[__MigrationsHistory]
    WHERE [MigrationId] = N'tests_1_0_0'
)
BEGIN
    CREATE TABLE [tests].[Parties] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NULL,
        [Phone] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_Parties] PRIMARY KEY ([Id])
    );
    DECLARE @description AS sql_variant;
    SET @description = N'comment';
    EXEC sp_addextendedproperty 'MS_Description', @description, 'SCHEMA', N'tests', 'TABLE', N'Parties';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [tests].[__MigrationsHistory]
    WHERE [MigrationId] = N'tests_1_0_0'
)
BEGIN
    CREATE TABLE [tests].[Customers] (
        [Id] uniqueidentifier NOT NULL,
        [Level] int NULL,
        CONSTRAINT [PK_Customers] PRIMARY KEY ([Id])
    );
    DECLARE @description1 AS sql_variant;
    SET @description1 = N'comment';
    EXEC sp_addextendedproperty 'MS_Description', @description1, 'SCHEMA', N'tests', 'TABLE', N'Customers';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [tests].[__MigrationsHistory]
    WHERE [MigrationId] = N'tests_1_0_0'
)
BEGIN
    INSERT INTO [tests].[__MigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'tests_1_0_0', N'{{VERSION}}');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [tests].[__MigrationsHistory]
    WHERE [MigrationId] = N'tests_1_0_1'
)
BEGIN
    ALTER TABLE [tests].[Customers] ADD [Name] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [tests].[__MigrationsHistory]
    WHERE [MigrationId] = N'tests_1_0_1'
)
BEGIN
    ALTER TABLE [tests].[Customers] ADD [Phone] nvarchar(30) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [tests].[__MigrationsHistory]
    WHERE [MigrationId] = N'tests_1_0_1'
)
BEGIN
    UPDATE
    [tests].[Customers]
    SET
    	[tests].[Customers].[Name] = BaseRecords.[Name],
    	[tests].[Customers].[Phone] = BaseRecords.[Phone]
    FROM
        [tests].[Customers] Records
    INNER JOIN
        [tests].[Parties] BaseRecords
    ON 
        records.Id = BaseRecords.Id;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [tests].[__MigrationsHistory]
    WHERE [MigrationId] = N'tests_1_0_1'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[tests].[Customers]') AND [c].[name] = N'Phone');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [tests].[Customers] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [tests].[Customers] ALTER COLUMN [Phone] nvarchar(30) NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [tests].[__MigrationsHistory]
    WHERE [MigrationId] = N'tests_1_0_1'
)
BEGIN
    INSERT INTO [tests].[__MigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'tests_1_0_1', N'{{VERSION}}');
END;
GO

