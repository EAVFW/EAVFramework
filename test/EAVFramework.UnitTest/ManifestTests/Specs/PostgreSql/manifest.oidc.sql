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
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'tests') THEN
            CREATE SCHEMA tests;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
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
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."Identities" (
        "Id" uuid NOT NULL,
        "Name" character varying(255) COLLATE eav_ci,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        CONSTRAINT "PK_Identities" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Identities_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Identities_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Identities_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id")
    );
    COMMENT ON TABLE tests."Identities" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."Servers" (
        "Id" uuid NOT NULL,
        "Name" character varying(255) COLLATE eav_ci,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "Heartbeat" timestamp with time zone,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        CONSTRAINT "PK_Servers" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Servers_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Servers_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Servers_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id")
    );
    COMMENT ON TABLE tests."Servers" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."EnvironmentVariables" (
        "Id" uuid NOT NULL,
        "Name" character varying(255) COLLATE eav_ci,
        "ApplicationName" character varying(100) COLLATE eav_ci,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        "ServerId" uuid,
        "Value" text COLLATE eav_ci,
        CONSTRAINT "PK_EnvironmentVariables" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_EnvironmentVariables_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_EnvironmentVariables_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_EnvironmentVariables_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_EnvironmentVariables_Servers_ServerId" FOREIGN KEY ("ServerId") REFERENCES tests."Servers" ("Id")
    );
    COMMENT ON TABLE tests."EnvironmentVariables" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."OpenIdConnectClients" (
        "Id" uuid NOT NULL,
        "AbsoluteRefreshTokenLifetime" integer,
        "AccessTokenLifetime" integer,
        "AccessTokenType" integer,
        "AllowAccessTokensViaBrowser" boolean,
        "AllowedCORSOrigins" text COLLATE eav_ci,
        "AllowedScopes" text COLLATE eav_ci,
        "AllowOfflineAccess" boolean,
        "AllowPlainTextPKCE" boolean,
        "AllowRememberConsent" boolean,
        "AlwaysIncludeUserClaimsInIdToken" boolean,
        "AlwaysSendClientClaims" boolean,
        "AuthorizationCodeLifetime" integer,
        "BackChannelLogoutSessionRequired" boolean,
        "BackChannelLogoutURI" character varying(100) COLLATE eav_ci,
        "Claims" text COLLATE eav_ci,
        "ClientCLaimsPrefix" character varying(100) COLLATE eav_ci,
        "ClientId" character varying(100) COLLATE eav_ci,
        "ClientSecret" character varying(100) COLLATE eav_ci,
        "ClientUri" character varying(100) COLLATE eav_ci,
        "ConsentLifetime" integer,
        "ConsentType" integer,
        "Description" text COLLATE eav_ci,
        "DeviceCodeLifetime" integer,
        "EnableLocalLogin" boolean,
        "FrontChannelLogoutSessionRequired" boolean,
        "FrontChannelLogoutURI" character varying(100) COLLATE eav_ci,
        "IdentityProviderRestrictions" text COLLATE eav_ci,
        "IdentityTokenLifetime" integer,
        "IncludeJWTId" boolean,
        "LogoUri" character varying(100) COLLATE eav_ci,
        "PairWiseSubjectSalt" character varying(100) COLLATE eav_ci,
        "PostLogoutRedirectURIs" text COLLATE eav_ci,
        "Properties" text COLLATE eav_ci,
        "ProtocolType" integer,
        "RedirectUris" text COLLATE eav_ci,
        "RefreshTokenExpiration" integer,
        "RefreshTokenUsage" integer,
        "RequireClientSecret" boolean,
        "RequireConsent" boolean,
        "RequirePKCE" boolean,
        "RequireRequestObject" boolean,
        "SlidingRefreshTokenLifetime" integer,
        "Status" integer,
        "Type" integer NOT NULL,
        "UpdateAccessTokenClaimsOnRefresh" boolean,
        "UserCodeType" character varying(100) COLLATE eav_ci,
        "UserSSOLifetime" integer,
        CONSTRAINT "PK_OpenIdConnectClients" PRIMARY KEY ("Id")
    );
    COMMENT ON TABLE tests."OpenIdConnectClients" IS 'comment';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AbsoluteRefreshTokenLifetime" IS 'Maximum lifetime of a refresh token in secords';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AccessTokenLifetime" IS 'Lifetime of access token in seconds';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AccessTokenType" IS 'Specifies wheter the access token is a reference token or a self contained JWT token';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AllowAccessTokensViaBrowser" IS 'Controls whether accesss tokens are transmitted via the browser for this client. This can prevent accidential leakage of access tokens when multiple resposne types are allowed.';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AllowedCORSOrigins" IS 'Specifies the allowed CORS origins for JavaScript clients';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AllowedScopes" IS 'Specifies the API scopes that the client is allowed to request, if empty, the client cant access any scopes';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AllowPlainTextPKCE" IS 'Specifies whether a proof key can be sent using plain method (not recommended)';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AllowRememberConsent" IS 'Specifies whether user can choose to store consent decisions';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AlwaysIncludeUserClaimsInIdToken" IS 'When requesting both an id token and access token, should the user claims always be added to the id token instead of requiring the client to use the userinfo endpoint';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AlwaysSendClientClaims" IS 'Specifies if Client Claims always should be included in accesss token, or only for client credentials flow';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."AuthorizationCodeLifetime" IS 'Lifetime of authorization code in secords';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."BackChannelLogoutSessionRequired" IS 'Specifies if the users sessions id should be sent to BackChannelLogoutUri';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."BackChannelLogoutURI" IS 'Specifies logout URI at client for HTTP back-channel based logout.';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."Claims" IS 'Specifies claims that is included in the access token for the client';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."ClientCLaimsPrefix" IS 'Specifies a value to prefix client claim types';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."ClientId" IS 'Unique ID of the client';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."ClientSecret" IS 'Unique ID of the client';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."ClientUri" IS 'URI to further information about the client (used on consent screen)';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."ConsentLifetime" IS 'Lifetime of a user consent in seconds (defaults no expiration)';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."Description" IS 'The description of the client';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."DeviceCodeLifetime" IS 'The device code lifetime';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."EnableLocalLogin" IS 'Specifies if local login is enabled for this client';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."FrontChannelLogoutSessionRequired" IS 'Specifies if the users sessions id should be sent to FrontChannelLogoutUri';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."FrontChannelLogoutURI" IS 'Specifies logout URI at client for HTTP front-channel based logout';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."IdentityProviderRestrictions" IS 'Specifies which external IdPs can be used with this client';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."IdentityTokenLifetime" IS 'Lifetime of the identity token in seconds';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."IncludeJWTId" IS 'Specifies if JWT access token should include an identifier';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."LogoUri" IS 'URI to client logo (used on consent screen)';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."PairWiseSubjectSalt" IS 'Specifies a salt value used in pair-wise subjectId generation for users of this client';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."PostLogoutRedirectURIs" IS 'Specifies allowed URIs to redirect to after logout';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."Properties" IS 'Specifies custom properties for the client';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."ProtocolType" IS 'The protocol type';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."RedirectUris" IS 'Specifies allowed URIs to return tokens or authorization codes to';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."RefreshTokenExpiration" IS 'Specifies if using absolute expiration or sliding expiration';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."RefreshTokenUsage" IS 'Specify if the refresh handle will be updated when refreshing tokens';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."RequireClientSecret" IS 'If set to false, no client secret is needed to request tokens at the token endpoint';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."RequireConsent" IS 'Specifies whether a consent screen is required';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."RequirePKCE" IS 'Specifies whether a proof key is required for authorization code based token requests';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."RequireRequestObject" IS 'Specifies whether the client must use a request object on authorization requests';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."SlidingRefreshTokenLifetime" IS 'Sliding lifetime of a refresh token in secords';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."Status" IS 'Specifies if the client is enabled';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."UpdateAccessTokenClaimsOnRefresh" IS 'Specifies if access token and claims should be updated on a refresh token request';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."UserCodeType" IS 'Specifies the type of device flow user code';
    COMMENT ON COLUMN tests."OpenIdConnectClients"."UserSSOLifetime" IS 'The maximum duration (in seconds) since the last time the user authenticated (defaults no expiration)';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE UNIQUE INDEX "IX_OpenIdConnectClients_Client Id" ON tests."OpenIdConnectClients" ("ClientId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."SystemUsers" (
        "Id" uuid NOT NULL,
        "Email" character varying(100) COLLATE eav_ci,
        CONSTRAINT "PK_SystemUsers" PRIMARY KEY ("Id")
    );
    COMMENT ON TABLE tests."SystemUsers" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."SecurityGroups" (
        "Id" uuid NOT NULL,
        "ExternalId" character varying(100) COLLATE eav_ci,
        "IsBusinessUnit" boolean,
        CONSTRAINT "PK_SecurityGroups" PRIMARY KEY ("Id")
    );
    COMMENT ON TABLE tests."SecurityGroups" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE UNIQUE INDEX "IX_SecurityGroups_ExternalId" ON tests."SecurityGroups" ("ExternalId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."Documents" (
        "Id" uuid NOT NULL,
        "Name" character varying(255) COLLATE eav_ci,
        "Compressed" boolean,
        "Container" character varying(100) COLLATE eav_ci,
        "ContentType" character varying(100) COLLATE eav_ci,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "Data" bytea,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "Path" character varying(512) COLLATE eav_ci,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        "Size" integer,
        CONSTRAINT "PK_Documents" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Documents_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Documents_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Documents_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id")
    );
    COMMENT ON TABLE tests."Documents" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."Permissions" (
        "Id" uuid NOT NULL,
        "Name" character varying(255) COLLATE eav_ci,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "Description" text COLLATE eav_ci,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        CONSTRAINT "PK_Permissions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Permissions_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Permissions_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Permissions_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id")
    );
    COMMENT ON TABLE tests."Permissions" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE UNIQUE INDEX "IX_Permissions_Name" ON tests."Permissions" ("Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."SecurityRoles" (
        "Id" uuid NOT NULL,
        "Name" character varying(255) COLLATE eav_ci,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "Description" text COLLATE eav_ci,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        CONSTRAINT "PK_SecurityRoles" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SecurityRoles_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityRoles_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityRoles_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id")
    );
    COMMENT ON TABLE tests."SecurityRoles" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."SecurityRolePermissions" (
        "Id" uuid NOT NULL,
        "Name" character varying(255) COLLATE eav_ci,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "PermissionId" uuid NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        "SecurityRoleId" uuid NOT NULL,
        CONSTRAINT "PK_SecurityRolePermissions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SecurityRolePermissions_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityRolePermissions_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityRolePermissions_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityRolePermissions_Permissions_PermissionId" FOREIGN KEY ("PermissionId") REFERENCES tests."Permissions" ("Id"),
        CONSTRAINT "FK_SecurityRolePermissions_SecurityRoles_SecurityRoleId" FOREIGN KEY ("SecurityRoleId") REFERENCES tests."SecurityRoles" ("Id")
    );
    COMMENT ON TABLE tests."SecurityRolePermissions" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE INDEX "IX_SecurityRolePermissions_PermissionId" ON tests."SecurityRolePermissions" ("PermissionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE UNIQUE INDEX "IX_SecurityRolePermissions_RolePermission" ON tests."SecurityRolePermissions" ("SecurityRoleId", "PermissionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."SecurityRoleAssignments" (
        "Id" uuid NOT NULL,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "IdentityId" uuid NOT NULL,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        "SecurityRoleId" uuid NOT NULL,
        CONSTRAINT "PK_SecurityRoleAssignments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SecurityRoleAssignments_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityRoleAssignments_Identities_IdentityId" FOREIGN KEY ("IdentityId") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityRoleAssignments_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityRoleAssignments_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityRoleAssignments_SecurityRoles_SecurityRoleId" FOREIGN KEY ("SecurityRoleId") REFERENCES tests."SecurityRoles" ("Id")
    );
    COMMENT ON TABLE tests."SecurityRoleAssignments" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE INDEX "IX_SecurityRoleAssignments_IdentityId" ON tests."SecurityRoleAssignments" ("IdentityId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE UNIQUE INDEX "IX_SecurityRoleAssignments_IdentityRole" ON tests."SecurityRoleAssignments" ("SecurityRoleId", "IdentityId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."SecurityGroupMembers" (
        "Id" uuid NOT NULL,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "IdentityId" uuid NOT NULL,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        "SecurityGroupId" uuid NOT NULL,
        CONSTRAINT "PK_SecurityGroupMembers" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SecurityGroupMembers_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityGroupMembers_Identities_IdentityId" FOREIGN KEY ("IdentityId") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityGroupMembers_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityGroupMembers_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_SecurityGroupMembers_SecurityGroups_SecurityGroupId" FOREIGN KEY ("SecurityGroupId") REFERENCES tests."SecurityGroups" ("Id")
    );
    COMMENT ON TABLE tests."SecurityGroupMembers" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE INDEX "IX_SecurityGroupMembers_IdentityId" ON tests."SecurityGroupMembers" ("IdentityId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE UNIQUE INDEX "IX_SecurityGroupMembers_SecurityGroupIdentity" ON tests."SecurityGroupMembers" ("SecurityGroupId", "IdentityId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."RecordShares" (
        "Id" uuid NOT NULL,
        "Identity" character varying(255) COLLATE eav_ci,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "EntityName" character varying(100) COLLATE eav_ci NOT NULL,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "PermissionId" uuid NOT NULL,
        "RecordId" uuid NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        CONSTRAINT "PK_RecordShares" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_RecordShares_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_RecordShares_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_RecordShares_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_RecordShares_Permissions_PermissionId" FOREIGN KEY ("PermissionId") REFERENCES tests."Permissions" ("Id")
    );
    COMMENT ON TABLE tests."RecordShares" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE INDEX "IX_RecordShares_PermissionId" ON tests."RecordShares" ("PermissionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."Signins" (
        "Id" uuid NOT NULL,
        "Claims" text COLLATE eav_ci,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "IdentityId" uuid NOT NULL,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "Properties" text COLLATE eav_ci,
        "Provider" character varying(100) COLLATE eav_ci,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        "SessionId" character varying(64) COLLATE eav_ci,
        "Status" integer,
        CONSTRAINT "PK_Signins" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Signins_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Signins_Identities_IdentityId" FOREIGN KEY ("IdentityId") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Signins_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_Signins_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id")
    );
    COMMENT ON TABLE tests."Signins" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE INDEX "IX_Signins_IdentityId" ON tests."Signins" ("IdentityId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."WorkflowRuns" (
        "Id" uuid NOT NULL,
        "Name" character varying(255) COLLATE eav_ci,
        "CreatedById" uuid NOT NULL,
        "CreatedOn" timestamp with time zone NOT NULL,
        "ModifiedById" uuid NOT NULL,
        "ModifiedOn" timestamp with time zone NOT NULL,
        "OwnerId" uuid NOT NULL,
        "RowVersion" bytea NOT NULL DEFAULT BYTEA E'\\x0000000000000000',
        "State" bytea,
        CONSTRAINT "PK_WorkflowRuns" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_WorkflowRuns_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_WorkflowRuns_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES tests."Identities" ("Id"),
        CONSTRAINT "FK_WorkflowRuns_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES tests."Identities" ("Id")
    );
    COMMENT ON TABLE tests."WorkflowRuns" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."AllowedGrantTypes" (
        "Id" uuid NOT NULL,
        "AllowedGrantTypeValue" integer,
        "OpenIdConnectClientId" uuid,
        CONSTRAINT "PK_AllowedGrantTypes" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_AllowedGrantTypes_OpenIdConnectClients_OpenIdConnectClientId" FOREIGN KEY ("OpenIdConnectClientId") REFERENCES tests."OpenIdConnectClients" ("Id")
    );
    COMMENT ON TABLE tests."AllowedGrantTypes" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE UNIQUE INDEX "IX_AllowedGrantTypes_OpenId Connect ClientValue" ON tests."AllowedGrantTypes" ("OpenIdConnectClientId", "AllowedGrantTypeValue");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE TABLE tests."AllowedIdentityTokenSigningAlgorithm" (
        "Id" uuid NOT NULL,
        "AllowedIdentityTokenSigningAlgorithmValue" integer,
        "OpenIdConnectClientId" uuid,
        CONSTRAINT "PK_AllowedIdentityTokenSigningAlgorithm" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_AllowedIdentityTokenSigningAlgorithm_OpenIdConnectC_B59BBD0A" FOREIGN KEY ("OpenIdConnectClientId") REFERENCES tests."OpenIdConnectClients" ("Id")
    );
    COMMENT ON TABLE tests."AllowedIdentityTokenSigningAlgorithm" IS 'comment';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    CREATE UNIQUE INDEX "IX_AllowedIdentityTokenSigningAlgorithm_OpenId Connect_B7F54C24" ON tests."AllowedIdentityTokenSigningAlgorithm" ("OpenIdConnectClientId", "AllowedIdentityTokenSigningAlgorithmValue");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM tests."__MigrationsHistory" WHERE "MigrationId" = 'tests_1_0_8') THEN
    INSERT INTO tests."__MigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('tests_1_0_8', '{{VERSION}}');
    END IF;
END $EF$;
