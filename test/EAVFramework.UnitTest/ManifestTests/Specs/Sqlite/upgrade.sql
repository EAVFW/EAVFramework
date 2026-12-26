-- For an empty database only. An app upgrades its own database when it migrates.

CREATE TABLE IF NOT EXISTS "__MigrationsHistory" (
    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___MigrationsHistory" PRIMARY KEY,
    "ProductVersion" TEXT NOT NULL
);

CREATE TABLE "Parties" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_Parties" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "Phone" TEXT COLLATE NOCASE NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000'
);

CREATE TABLE "Customers" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_Customers" PRIMARY KEY,
    "Level" INTEGER NULL
);

CREATE UNIQUE INDEX "IX_Customers_Name" ON "Customers" ("Level");

CREATE TABLE "Orders" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_Orders" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "Amount" TEXT NULL,
    "CustomerId" TEXT NULL,
    "Due" TEXT NULL,
    "Notes" TEXT COLLATE NOCASE NULL,
    "Quantity" INTEGER NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    "Time" INTEGER NULL,
    "Weight" REAL NULL,
    CONSTRAINT "FK_Orders_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id")
);

CREATE UNIQUE INDEX "IX_Orders_Name" ON "Orders" ("Weight");

CREATE TABLE "OpenIdConnectAuthorizationScopeReferences" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_OpenIdConnectAuthorizationScopeReferences" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "OpenIdConnectAuthorizationOrderOneId" TEXT NULL,
    "OpenIdConnectAuthorizationOrderTwoId" TEXT NULL,
    CONSTRAINT "FK_OpenIdConnectAuthorizationScopeReferences_Orders_OpenIdConnectAuthorizationOrderOneId" FOREIGN KEY ("OpenIdConnectAuthorizationOrderOneId") REFERENCES "Orders" ("Id"),
    CONSTRAINT "FK_OpenIdConnectAuthorizationScopeReferences_Orders_OpenIdConnectAuthorizationOrderTwoId" FOREIGN KEY ("OpenIdConnectAuthorizationOrderTwoId") REFERENCES "Orders" ("Id")
);

INSERT INTO "__MigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('tests_1_0_0', '{{VERSION}}');

ALTER TABLE "Orders" ADD "ParentId" TEXT NULL;

CREATE INDEX "IX_Orders_ParentId" ON "Orders" ("ParentId");

ALTER TABLE "Orders" ADD "Phone" TEXT COLLATE NOCASE NULL;

ALTER TABLE "Orders" RENAME COLUMN "Quantity" TO "ef_old_Quantity";
ALTER TABLE "Orders" ADD "Quantity" TEXT NULL CONSTRAINT "a value of Orders.Quantity does not fit in its new type" CHECK (abs(CAST("Quantity" AS REAL)) < 1e14);
UPDATE "Orders" SET "Quantity" = "ef_old_Quantity" || '.0' WHERE "ef_old_Quantity" IS NOT NULL;

CREATE TABLE "Products" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_Products" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "OrderId" TEXT NULL,
    CONSTRAINT "FK_Products_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES "Orders" ("Id")
);

CREATE UNIQUE INDEX "IX_Products_Name" ON "Products" ("Name");

CREATE TABLE "ef_temp_Orders" (
    "Id" TEXT NOT NULL CONSTRAINT "PK_Orders" PRIMARY KEY,
    "Amount" TEXT NULL,
    "CustomerId" TEXT NULL,
    "Due" TEXT NOT NULL,
    "Name" TEXT COLLATE NOCASE NULL,
    "Notes" TEXT COLLATE NOCASE NULL,
    "ParentId" TEXT NULL,
    "Phone" TEXT COLLATE NOCASE NULL,
    "Quantity" TEXT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    "Time" INTEGER NULL,
    "Weight" REAL NULL,
    CONSTRAINT "FK_Orders_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_Orders_Orders_ParentId" FOREIGN KEY ("ParentId") REFERENCES "Orders" ("Id")
);

INSERT INTO "ef_temp_Orders" ("Id", "Amount", "CustomerId", "Due", "Name", "Notes", "ParentId", "Phone", "Quantity", "RowVersion", "Time", "Weight")
SELECT "Id", "Amount", "CustomerId", "Due", "Name", "Notes", "ParentId", "Phone", "Quantity", "RowVersion", "Time", "Weight"
FROM "Orders";

PRAGMA foreign_keys = 0;

DROP TABLE "Orders";

ALTER TABLE "ef_temp_Orders" RENAME TO "Orders";

PRAGMA foreign_keys = 1;

CREATE UNIQUE INDEX "IX_Orders_Name" ON "Orders" ("Weight");

CREATE INDEX "IX_Orders_ParentId" ON "Orders" ("ParentId");

INSERT INTO "__MigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('tests_1_0_1', '{{VERSION}}');

ALTER TABLE "Customers" ADD "Name" TEXT COLLATE NOCASE NULL;

ALTER TABLE "Customers" ADD "Phone" TEXT COLLATE NOCASE NULL;

ALTER TABLE "Customers" ADD "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000';

UPDATE "Customers" SET
    "Name" = (SELECT b."Name" FROM "Parties" b WHERE b."Id" = "Customers"."Id"),
    "Phone" = (SELECT b."Phone" FROM "Parties" b WHERE b."Id" = "Customers"."Id");

CREATE TABLE "ef_temp_Customers" (
    "Id" TEXT NOT NULL CONSTRAINT "PK_Customers" PRIMARY KEY,
    "Level" INTEGER NULL,
    "Name" TEXT COLLATE NOCASE NULL,
    "Phone" TEXT COLLATE NOCASE NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000'
);

INSERT INTO "ef_temp_Customers" ("Id", "Level", "Name", "Phone", "RowVersion")
SELECT "Id", "Level", "Name", "Phone", "RowVersion"
FROM "Customers";

PRAGMA foreign_keys = 0;

DROP TABLE "Customers";

ALTER TABLE "ef_temp_Customers" RENAME TO "Customers";

PRAGMA foreign_keys = 1;

CREATE UNIQUE INDEX "IX_Customers_Name" ON "Customers" ("Level");

INSERT INTO "__MigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('tests_1_0_2', '{{VERSION}}');

