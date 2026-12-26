DO $history$
BEGIN
    IF to_regclass('"tests"."__MigrationsHistory"') IS NULL THEN
        DO $EF$
        BEGIN
            IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'tests') THEN
                CREATE SCHEMA tests;
            END IF;
        END $EF$;
        CREATE TABLE tests."__MigrationsHistory" (
            "MigrationId" character varying(150) NOT NULL,
            "ProductVersion" character varying(32) NOT NULL,
            CONSTRAINT "PK___MigrationsHistory" PRIMARY KEY ("MigrationId")
        );
    END IF;
END $history$;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_0') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'tests') THEN
            CREATE SCHEMA tests;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_0') THEN
    DO $collation$
    BEGIN
        IF to_regcollation('"eav_ci"') IS NULL THEN
            CREATE COLLATION "eav_ci" (provider = icu, locale = 'und-u-ks-level2', deterministic = false);
        END IF;
    END $collation$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_0') THEN
    CREATE TABLE tests."Parties" (
        "Id" uuid NOT NULL,
        "Name" character varying(100) COLLATE eav_ci,
        "Phone" character varying(30) COLLATE eav_ci NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        CONSTRAINT "PK_Parties" PRIMARY KEY ("Id")
    );
    COMMENT ON TABLE tests."Parties" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_0') THEN
    CREATE TABLE tests."Customers" (
        "Id" uuid NOT NULL,
        "Level" integer,
        CONSTRAINT "PK_Customers" PRIMARY KEY ("Id")
    );
    COMMENT ON TABLE tests."Customers" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_0') THEN
    CREATE UNIQUE INDEX "IX_Customers_Name" ON tests."Customers" ("Level");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_0') THEN
    CREATE TABLE tests."Orders" (
        "Id" uuid NOT NULL,
        "Name" character varying(50) COLLATE eav_ci,
        "Amount" numeric(18,4),
        "CustomerId" uuid,
        "Due" timestamp with time zone,
        "Notes" text COLLATE eav_ci,
        "Quantity" integer,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        "Time" interval,
        "Weight" double precision,
        CONSTRAINT "PK_Orders" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Orders_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES tests."Customers" ("Id")
    );
    COMMENT ON TABLE tests."Orders" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_0') THEN
    CREATE UNIQUE INDEX "IX_Orders_Name" ON tests."Orders" ("Weight");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_0') THEN
    CREATE TABLE tests."OpenIdConnectAuthorizationScopeReferences" (
        "Id" uuid NOT NULL,
        "Name" character varying(255) COLLATE eav_ci,
        "OpenIdConnectAuthorizationOrderOneId" uuid,
        "OpenIdConnectAuthorizationOrderTwoId" uuid,
        CONSTRAINT "PK_OpenIdConnectAuthorizationScopeReferences" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_OpenIdConnectAuthorizationScopeReferences_Orders_Op_BB8F15E7" FOREIGN KEY ("OpenIdConnectAuthorizationOrderOneId") REFERENCES tests."Orders" ("Id"),
        CONSTRAINT "FK_OpenIdConnectAuthorizationScopeReferences_Orders_Op_8F786404" FOREIGN KEY ("OpenIdConnectAuthorizationOrderTwoId") REFERENCES tests."Orders" ("Id")
    );
    COMMENT ON TABLE tests."OpenIdConnectAuthorizationScopeReferences" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_0') THEN
    INSERT INTO tests."__MigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('tests_1_0_0', '{{VERSION}}');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    ALTER TABLE tests."Orders" ADD "ParentId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    ALTER TABLE tests."Orders" ADD CONSTRAINT "FK_Orders_Orders_ParentId" FOREIGN KEY ("ParentId") REFERENCES tests."Orders" ("Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    CREATE INDEX "IX_Orders_ParentId" ON tests."Orders" ("ParentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    ALTER TABLE tests."Orders" ADD "Phone" character varying(30) COLLATE eav_ci;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    ALTER TABLE tests."Orders" ALTER COLUMN "Name" TYPE character varying(200) COLLATE eav_ci;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    ALTER TABLE tests."Orders" ALTER COLUMN "Quantity" TYPE numeric(18,4);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    ALTER TABLE tests."Orders" ALTER COLUMN "Due" TYPE timestamp with time zone;
    ALTER TABLE tests."Orders" ALTER COLUMN "Due" SET NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    ALTER TABLE tests."Orders" DROP CONSTRAINT "FK_Orders_Customers_CustomerId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    ALTER TABLE tests."Orders" ADD CONSTRAINT "FK_Orders_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES tests."Customers" ("Id") ON DELETE CASCADE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    CREATE TABLE tests."Products" (
        "Id" uuid NOT NULL,
        "Name" character varying(255) COLLATE eav_ci,
        "OrderId" uuid,
        CONSTRAINT "PK_Products" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Products_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES tests."Orders" ("Id")
    );
    COMMENT ON TABLE tests."Products" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    CREATE UNIQUE INDEX "IX_Products_Name" ON tests."Products" ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_1') THEN
    INSERT INTO tests."__MigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('tests_1_0_1', '{{VERSION}}');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_2') THEN
    ALTER TABLE tests."Customers" ADD "Name" character varying(100) COLLATE eav_ci;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_2') THEN
    ALTER TABLE tests."Customers" ADD "Phone" character varying(30) COLLATE eav_ci;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_2') THEN
    ALTER TABLE tests."Customers" ADD "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_2') THEN
    UPDATE "tests"."Customers" SET
        "Name" = (SELECT b."Name" FROM "tests"."Parties" b WHERE b."Id" = "tests"."Customers"."Id"),
        "Phone" = (SELECT b."Phone" FROM "tests"."Parties" b WHERE b."Id" = "tests"."Customers"."Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_2') THEN
    ALTER TABLE tests."Customers" ALTER COLUMN "Phone" TYPE character varying(30) COLLATE eav_ci;
    ALTER TABLE tests."Customers" ALTER COLUMN "Phone" SET NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_2') THEN
    INSERT INTO tests."__MigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('tests_1_0_2', '{{VERSION}}');
    END IF;
END $EF$;
