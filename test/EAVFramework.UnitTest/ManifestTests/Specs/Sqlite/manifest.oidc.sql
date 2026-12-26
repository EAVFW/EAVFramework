-- For an empty database only. An app upgrades its own database when it migrates.

CREATE TABLE IF NOT EXISTS "__MigrationsHistory" (
    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___MigrationsHistory" PRIMARY KEY,
    "ProductVersion" TEXT NOT NULL
);

CREATE TABLE "Identities" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_Identities" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    CONSTRAINT "FK_Identities_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Identities_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Identities_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id")
);

CREATE TABLE "Servers" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_Servers" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "Heartbeat" TEXT NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    CONSTRAINT "FK_Servers_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Servers_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Servers_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id")
);

CREATE TABLE "EnvironmentVariables" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_EnvironmentVariables" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "ApplicationName" TEXT COLLATE NOCASE NULL,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    "ServerId" TEXT NULL,
    "Value" TEXT COLLATE NOCASE NULL,
    CONSTRAINT "FK_EnvironmentVariables_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_EnvironmentVariables_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_EnvironmentVariables_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_EnvironmentVariables_Servers_ServerId" FOREIGN KEY ("ServerId") REFERENCES "Servers" ("Id")
);

CREATE TABLE "OpenIdConnectClients" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_OpenIdConnectClients" PRIMARY KEY,

    -- Maximum lifetime of a refresh token in secords
    "AbsoluteRefreshTokenLifetime" INTEGER NULL,

    -- Lifetime of access token in seconds
    "AccessTokenLifetime" INTEGER NULL,

    -- Specifies wheter the access token is a reference token or a self contained JWT token
    "AccessTokenType" INTEGER NULL,

    -- Controls whether accesss tokens are transmitted via the browser for this client. This can prevent accidential leakage of access tokens when multiple resposne types are allowed.
    "AllowAccessTokensViaBrowser" INTEGER NULL,

    -- Specifies the allowed CORS origins for JavaScript clients
    "AllowedCORSOrigins" TEXT COLLATE NOCASE NULL,

    -- Specifies the API scopes that the client is allowed to request, if empty, the client cant access any scopes
    "AllowedScopes" TEXT COLLATE NOCASE NULL,

    "AllowOfflineAccess" INTEGER NULL,

    -- Specifies whether a proof key can be sent using plain method (not recommended)
    "AllowPlainTextPKCE" INTEGER NULL,

    -- Specifies whether user can choose to store consent decisions
    "AllowRememberConsent" INTEGER NULL,

    -- When requesting both an id token and access token, should the user claims always be added to the id token instead of requiring the client to use the userinfo endpoint
    "AlwaysIncludeUserClaimsInIdToken" INTEGER NULL,

    -- Specifies if Client Claims always should be included in accesss token, or only for client credentials flow
    "AlwaysSendClientClaims" INTEGER NULL,

    -- Lifetime of authorization code in secords
    "AuthorizationCodeLifetime" INTEGER NULL,

    -- Specifies if the users sessions id should be sent to BackChannelLogoutUri
    "BackChannelLogoutSessionRequired" INTEGER NULL,

    -- Specifies logout URI at client for HTTP back-channel based logout.
    "BackChannelLogoutURI" TEXT COLLATE NOCASE NULL,

    -- Specifies claims that is included in the access token for the client
    "Claims" TEXT COLLATE NOCASE NULL,

    -- Specifies a value to prefix client claim types
    "ClientCLaimsPrefix" TEXT COLLATE NOCASE NULL,

    -- Unique ID of the client
    "ClientId" TEXT COLLATE NOCASE NULL,

    -- Unique ID of the client
    "ClientSecret" TEXT COLLATE NOCASE NULL,

    -- URI to further information about the client (used on consent screen)
    "ClientUri" TEXT COLLATE NOCASE NULL,

    -- Lifetime of a user consent in seconds (defaults no expiration)
    "ConsentLifetime" INTEGER NULL,

    "ConsentType" INTEGER NULL,

    -- The description of the client
    "Description" TEXT COLLATE NOCASE NULL,

    -- The device code lifetime
    "DeviceCodeLifetime" INTEGER NULL,

    -- Specifies if local login is enabled for this client
    "EnableLocalLogin" INTEGER NULL,

    -- Specifies if the users sessions id should be sent to FrontChannelLogoutUri
    "FrontChannelLogoutSessionRequired" INTEGER NULL,

    -- Specifies logout URI at client for HTTP front-channel based logout
    "FrontChannelLogoutURI" TEXT COLLATE NOCASE NULL,

    -- Specifies which external IdPs can be used with this client
    "IdentityProviderRestrictions" TEXT COLLATE NOCASE NULL,

    -- Lifetime of the identity token in seconds
    "IdentityTokenLifetime" INTEGER NULL,

    -- Specifies if JWT access token should include an identifier
    "IncludeJWTId" INTEGER NULL,

    -- URI to client logo (used on consent screen)
    "LogoUri" TEXT COLLATE NOCASE NULL,

    -- Specifies a salt value used in pair-wise subjectId generation for users of this client
    "PairWiseSubjectSalt" TEXT COLLATE NOCASE NULL,

    -- Specifies allowed URIs to redirect to after logout
    "PostLogoutRedirectURIs" TEXT COLLATE NOCASE NULL,

    -- Specifies custom properties for the client
    "Properties" TEXT COLLATE NOCASE NULL,

    -- The protocol type
    "ProtocolType" INTEGER NULL,

    -- Specifies allowed URIs to return tokens or authorization codes to
    "RedirectUris" TEXT COLLATE NOCASE NULL,

    -- Specifies if using absolute expiration or sliding expiration
    "RefreshTokenExpiration" INTEGER NULL,

    -- Specify if the refresh handle will be updated when refreshing tokens
    "RefreshTokenUsage" INTEGER NULL,

    -- If set to false, no client secret is needed to request tokens at the token endpoint
    "RequireClientSecret" INTEGER NULL,

    -- Specifies whether a consent screen is required
    "RequireConsent" INTEGER NULL,

    -- Specifies whether a proof key is required for authorization code based token requests
    "RequirePKCE" INTEGER NULL,

    -- Specifies whether the client must use a request object on authorization requests
    "RequireRequestObject" INTEGER NULL,

    -- Sliding lifetime of a refresh token in secords
    "SlidingRefreshTokenLifetime" INTEGER NULL,

    -- Specifies if the client is enabled
    "Status" INTEGER NULL,

    "Type" INTEGER NOT NULL,

    -- Specifies if access token and claims should be updated on a refresh token request
    "UpdateAccessTokenClaimsOnRefresh" INTEGER NULL,

    -- Specifies the type of device flow user code
    "UserCodeType" TEXT COLLATE NOCASE NULL,

    -- The maximum duration (in seconds) since the last time the user authenticated (defaults no expiration)
    "UserSSOLifetime" INTEGER NULL
);

CREATE UNIQUE INDEX "IX_OpenIdConnectClients_Client Id" ON "OpenIdConnectClients" ("ClientId");

CREATE TABLE "SystemUsers" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_SystemUsers" PRIMARY KEY,
    "Email" TEXT COLLATE NOCASE NULL
);

CREATE TABLE "SecurityGroups" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_SecurityGroups" PRIMARY KEY,
    "ExternalId" TEXT COLLATE NOCASE NULL,
    "IsBusinessUnit" INTEGER NULL
);

CREATE UNIQUE INDEX "IX_SecurityGroups_ExternalId" ON "SecurityGroups" ("ExternalId");

CREATE TABLE "Documents" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_Documents" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "Compressed" INTEGER NULL,
    "Container" TEXT COLLATE NOCASE NULL,
    "ContentType" TEXT COLLATE NOCASE NULL,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "Data" BLOB NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "Path" TEXT COLLATE NOCASE NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    "Size" INTEGER NULL,
    CONSTRAINT "FK_Documents_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Documents_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Documents_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id")
);

CREATE TABLE "Permissions" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_Permissions" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "Description" TEXT COLLATE NOCASE NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    CONSTRAINT "FK_Permissions_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Permissions_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Permissions_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id")
);

CREATE UNIQUE INDEX "IX_Permissions_Name" ON "Permissions" ("Name");

CREATE TABLE "SecurityRoles" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_SecurityRoles" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "Description" TEXT COLLATE NOCASE NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    CONSTRAINT "FK_SecurityRoles_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityRoles_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityRoles_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id")
);

CREATE TABLE "SecurityRolePermissions" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_SecurityRolePermissions" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "PermissionId" TEXT NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    "SecurityRoleId" TEXT NOT NULL,
    CONSTRAINT "FK_SecurityRolePermissions_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityRolePermissions_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityRolePermissions_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityRolePermissions_Permissions_PermissionId" FOREIGN KEY ("PermissionId") REFERENCES "Permissions" ("Id"),
    CONSTRAINT "FK_SecurityRolePermissions_SecurityRoles_SecurityRoleId" FOREIGN KEY ("SecurityRoleId") REFERENCES "SecurityRoles" ("Id")
);

CREATE INDEX "IX_SecurityRolePermissions_PermissionId" ON "SecurityRolePermissions" ("PermissionId");

CREATE UNIQUE INDEX "IX_SecurityRolePermissions_RolePermission" ON "SecurityRolePermissions" ("SecurityRoleId", "PermissionId");

CREATE TABLE "SecurityRoleAssignments" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_SecurityRoleAssignments" PRIMARY KEY,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "IdentityId" TEXT NOT NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    "SecurityRoleId" TEXT NOT NULL,
    CONSTRAINT "FK_SecurityRoleAssignments_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityRoleAssignments_Identities_IdentityId" FOREIGN KEY ("IdentityId") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityRoleAssignments_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityRoleAssignments_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityRoleAssignments_SecurityRoles_SecurityRoleId" FOREIGN KEY ("SecurityRoleId") REFERENCES "SecurityRoles" ("Id")
);

CREATE INDEX "IX_SecurityRoleAssignments_IdentityId" ON "SecurityRoleAssignments" ("IdentityId");

CREATE UNIQUE INDEX "IX_SecurityRoleAssignments_IdentityRole" ON "SecurityRoleAssignments" ("SecurityRoleId", "IdentityId");

CREATE TABLE "SecurityGroupMembers" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_SecurityGroupMembers" PRIMARY KEY,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "IdentityId" TEXT NOT NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    "SecurityGroupId" TEXT NOT NULL,
    CONSTRAINT "FK_SecurityGroupMembers_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityGroupMembers_Identities_IdentityId" FOREIGN KEY ("IdentityId") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityGroupMembers_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityGroupMembers_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_SecurityGroupMembers_SecurityGroups_SecurityGroupId" FOREIGN KEY ("SecurityGroupId") REFERENCES "SecurityGroups" ("Id")
);

CREATE INDEX "IX_SecurityGroupMembers_IdentityId" ON "SecurityGroupMembers" ("IdentityId");

CREATE UNIQUE INDEX "IX_SecurityGroupMembers_SecurityGroupIdentity" ON "SecurityGroupMembers" ("SecurityGroupId", "IdentityId");

CREATE TABLE "RecordShares" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_RecordShares" PRIMARY KEY,
    "Identity" TEXT COLLATE NOCASE NULL,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "EntityName" TEXT COLLATE NOCASE NOT NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "PermissionId" TEXT NOT NULL,
    "RecordId" TEXT NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    CONSTRAINT "FK_RecordShares_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_RecordShares_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_RecordShares_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_RecordShares_Permissions_PermissionId" FOREIGN KEY ("PermissionId") REFERENCES "Permissions" ("Id")
);

CREATE INDEX "IX_RecordShares_PermissionId" ON "RecordShares" ("PermissionId");

CREATE TABLE "Signins" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_Signins" PRIMARY KEY,
    "Claims" TEXT COLLATE NOCASE NULL,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "IdentityId" TEXT NOT NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "Properties" TEXT COLLATE NOCASE NULL,
    "Provider" TEXT COLLATE NOCASE NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    "SessionId" TEXT COLLATE NOCASE NULL,
    "Status" INTEGER NULL,
    CONSTRAINT "FK_Signins_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Signins_Identities_IdentityId" FOREIGN KEY ("IdentityId") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Signins_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_Signins_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id")
);

CREATE INDEX "IX_Signins_IdentityId" ON "Signins" ("IdentityId");

CREATE TABLE "WorkflowRuns" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_WorkflowRuns" PRIMARY KEY,
    "Name" TEXT COLLATE NOCASE NULL,
    "CreatedById" TEXT NOT NULL,
    "CreatedOn" TEXT NOT NULL,
    "ModifiedById" TEXT NOT NULL,
    "ModifiedOn" TEXT NOT NULL,
    "OwnerId" TEXT NOT NULL,
    "RowVersion" BLOB NOT NULL DEFAULT X'0000000000000000',
    "State" BLOB NULL,
    CONSTRAINT "FK_WorkflowRuns_Identities_CreatedById" FOREIGN KEY ("CreatedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_WorkflowRuns_Identities_ModifiedById" FOREIGN KEY ("ModifiedById") REFERENCES "Identities" ("Id"),
    CONSTRAINT "FK_WorkflowRuns_Identities_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Identities" ("Id")
);

CREATE TABLE "AllowedGrantTypes" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_AllowedGrantTypes" PRIMARY KEY,
    "AllowedGrantTypeValue" INTEGER NULL,
    "OpenIdConnectClientId" TEXT NULL,
    CONSTRAINT "FK_AllowedGrantTypes_OpenIdConnectClients_OpenIdConnectClientId" FOREIGN KEY ("OpenIdConnectClientId") REFERENCES "OpenIdConnectClients" ("Id")
);

CREATE UNIQUE INDEX "IX_AllowedGrantTypes_OpenId Connect ClientValue" ON "AllowedGrantTypes" ("OpenIdConnectClientId", "AllowedGrantTypeValue");

CREATE TABLE "AllowedIdentityTokenSigningAlgorithm" (
    -- comment

    "Id" TEXT NOT NULL CONSTRAINT "PK_AllowedIdentityTokenSigningAlgorithm" PRIMARY KEY,
    "AllowedIdentityTokenSigningAlgorithmValue" INTEGER NULL,
    "OpenIdConnectClientId" TEXT NULL,
    CONSTRAINT "FK_AllowedIdentityTokenSigningAlgorithm_OpenIdConnectClients_OpenIdConnectClientId" FOREIGN KEY ("OpenIdConnectClientId") REFERENCES "OpenIdConnectClients" ("Id")
);

CREATE UNIQUE INDEX "IX_AllowedIdentityTokenSigningAlgorithm_OpenId Connect ClientValue" ON "AllowedIdentityTokenSigningAlgorithm" ("OpenIdConnectClientId", "AllowedIdentityTokenSigningAlgorithmValue");

INSERT INTO "__MigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('tests_1_0_8', '{{VERSION}}');

