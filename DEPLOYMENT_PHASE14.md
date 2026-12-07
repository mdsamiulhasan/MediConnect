# MediConnect deployment and verification guide

This guide is preparation only. No publish, database script, schema change, or database write was performed.

## Requirements

- Windows Server or a supported Linux host with the .NET 9 ASP.NET Core runtime (or deploy self-contained after selecting a runtime identifier).
- SQL Server hosting the approved `MediConnect_DB` schema. Apply reviewed database setup/migration scripts through the database owner’s normal release process; do not run the Phase 13 notification script until it is reviewed and approved.
- Persistent, private writable storage for API content uploads. Keep the directory outside the public web root; grant write access only to the API identity and read access only as needed by the API.
- A reverse proxy or IIS configuration that terminates TLS and forwards the original scheme and client information safely.

## Production configuration

Supply settings through environment variables, a protected secret store, or the host’s secret manager. Do not put production secrets in tracked JSON files.

- API database: `ConnectionStrings__DefaultConnection` (or the existing `DefaultConnection` user-secret setting in development).
- API JWT: `JwtSettings__SecretKey`, `JwtSettings__Issuer`, `JwtSettings__Audience`, `JwtSettings__AccessTokenExpirationMinutes`. Use a random signing key of at least 32 bytes and protect/rotate it through the secret manager.
- API upload storage: `ContentUpload__StorageRootPath`, `ContentUpload__MaxFileSizeBytes`.
- API CORS: `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`, etc. Set exact HTTPS MVC origins. The API denies cross-origin browser requests if the list is empty.
- MVC API URL: `ApiSettings__BaseUrl`, set to the internal HTTPS API address.
- Optional public contact details: provide only confirmed contact settings after the organization approves their public display. The current Contact page explicitly reports when none are configured.

The MVC stores its JWT in server-side session. Configure HTTPS, secure session cookies, a shared/distributed session store for multi-instance hosting, and a suitable data protection key ring. Never render the token into HTML or JavaScript.

## Deployment sequence

1. Build and review the exact release commit; record the SDK/runtime and package warning state.
2. Back up the database and content storage; verify that both backups can be restored in an isolated recovery environment.
3. Review database schema differences and scripts with the database owner. Execute approved scripts separately under change control. This implementation did not execute SQL.
4. Configure API secrets and private storage permissions on the API host.
5. Deploy the API, enable HTTPS, set exact CORS origins, and verify health/Swagger exposure policy. Keep developer Swagger disabled in production.
6. Configure the MVC API base URL, HTTPS and persistent session/data protection keys; deploy the MVC app.
7. Configure structured logs, retention, access controls, alerting, and secret redaction. Do not log JWTs, connection strings, patient detail, or uploaded content.
8. Run the manual verification checklist below with approved existing accounts and controlled non-production data only after database/runtime access is authorized.

## Backup, cleanup, and recovery

Back up SQL Server and the content storage together so content metadata and files can be restored consistently. For content orphan reconciliation, first obtain the read-only candidate list from the authorized content storage endpoint, wait beyond the configured grace window, check the exact storage key against active references, inspect the file manually, then delete only the reviewed exact file under a separately approved maintenance procedure. Never bulk-delete candidates based only on a report. Failed physical deletion is logged for reconciliation.

## Production verification checklist

- Confirm the deployed DB name and schema with the database owner, then validate all used columns and indexes.
- Test anonymous Doctor directory/detail access, inactive profile exclusion, query pagination, and active chamber/schedule display.
- Verify public content is published, public, not soft-deleted, owned by the displayed Doctor, and that file streaming continues to authorize each request.
- Test report view/export with a role granted the matching permission and verify denied responses without it.
- After approval and applying `DatabaseScripts/Phase13_Notifications_Idempotent.sql`, test notification pagination, unread count, owner-only read/delete, and duplicate EventKey behavior. Notification producers are not yet wired to appointment/content/user lifecycle events.
- Test expired JWT redirect, logout, session expiry, CSRF protections on all mutations, file range requests, and downloads.
- Confirm logs contain no secrets or patient health information and confirm SQL/file backups can be restored.

## Current verification limits

No application runtime, API endpoint, live SQL Server, actual account, production host, external mail service, backup restoration, or performance benchmark was exercised as part of this change. The checked-in setup SQL was inspected only; no SQL was executed.
