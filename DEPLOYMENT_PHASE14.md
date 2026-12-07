# MediConnect deployment and verification guide

This guide is preparation only. No publish, database script, schema change, or database write was performed. Anonymous Doctor listings require the proposed `IsPublic` migration; without it the API returns a generic 503 and publishes no profiles.

## Requirements

- Windows Server or a supported Linux host with the .NET 9 ASP.NET Core runtime (or deploy self-contained after selecting a runtime identifier).
- SQL Server hosting the approved `MediConnect_DB` schema. Review the Phase 12 and Phase 13 proposals with the database owner; neither script has been executed.
- Persistent, private writable storage for API content uploads. Keep the directory outside the public web root; grant write access only to the API identity and read access only as needed by the API.
- A reverse proxy or IIS configuration that terminates TLS and forwards the original scheme and client information safely.

## Production configuration

Supply settings through environment variables, a protected secret store, or the host’s secret manager. Do not put production secrets in tracked JSON files.

- API database: `ConnectionStrings__DefaultConnection` (or the existing `DefaultConnection` user-secret setting in development).
- API JWT: `JwtSettings__SecretKey`, `JwtSettings__Issuer`, `JwtSettings__Audience`, `JwtSettings__AccessTokenExpirationMinutes`. Use a random signing key of at least 32 bytes and protect/rotate it through the secret manager.
- API upload storage: `ContentUpload__StorageRootPath`, `ContentUpload__MaxFileSizeBytes`.
- API CORS: `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`, etc. Set exact HTTPS MVC origins. The API denies cross-origin browser requests if the list is empty.
- API and MVC host filtering: set `AllowedHosts` to the production host names instead of leaving the development wildcard.
- MVC API URL: `ApiSettings__BaseUrl`, set to the internal HTTPS API address. It must be supplied for production startup; the development URL is stored only in development configuration.
- Optional public contact details: provide only confirmed contact settings after the organization approves their public display. The current Contact page explicitly reports when none are configured.

The MVC stores its JWT in server-side session. Configure HTTPS, secure session cookies, a shared/distributed session store for multi-instance hosting, and a suitable data protection key ring. Never render the token into HTML or JavaScript.

## Deployment sequence

1. Build and review the exact release commit; record the SDK/runtime and package warning state.
2. Back up the database and content storage; verify that both backups can be restored in an isolated recovery environment.
3. Review `DatabaseScripts/Phase12_PublicDoctorVisibility_Idempotent.sql` and `DatabaseScripts/Phase13_Notifications_Idempotent.sql` with the database owner. The Phase 12 migration adds `DoctorProfiles.IsPublic` defaulting to false; existing Doctors must be explicitly opted in by an authorized Super Admin. Neither migration was executed in this implementation.
4. Configure API secrets and private storage permissions on the API host.
5. Deploy the API, enable HTTPS, set exact CORS origins, and verify health/Swagger exposure policy. Keep developer Swagger disabled in production.
6. Configure the MVC API base URL, HTTPS and persistent session/data protection keys; deploy the MVC app.
7. Configure structured logs, retention, access controls, alerting, and secret redaction. Do not log JWTs, connection strings, patient detail, or uploaded content.
8. Run the manual verification checklist below using existing authorized accounts only. Do not create test accounts or a separate database. Any test that writes records requires explicit authorization for the target environment and test data.

## Backup, cleanup, and recovery

Back up SQL Server and the content storage together so content metadata and files can be restored consistently. For content orphan reconciliation, first obtain the read-only candidate list from the authorized content storage endpoint, wait beyond the configured grace window, check the exact storage key against active references, inspect the file manually, then delete only the reviewed exact file under a separately approved maintenance procedure. Never bulk-delete candidates based only on a report. Failed physical deletion is logged for reconciliation.

## Production verification checklist

- Confirm the deployed DB name and schema with the database owner, then validate all used columns and indexes.
- After the Phase 12 visibility migration is approved and applied, verify public-list opt-in using an existing Doctor record that is explicitly approved for public display. Confirm an active but opted-out Doctor remains hidden, and inactive Doctors remain hidden even when marked public. Verify an authorized Super Admin with `DOCTOR.MANAGE` and `DOCTOR.EDIT` can change opt-in; Doctor roles and anonymous callers must be denied.
- Test anonymous Doctor detail access, query pagination, and active chamber/schedule display. Confirm profile email, phone, account identifiers, and administrative fields are absent.
- Verify public content is published, public, not soft-deleted, owned by the displayed Doctor, and that file streaming continues to authorize each request.
- Test report presets and custom ranges, pagination, Doctor appointment statuses, specialty distribution, daily patient registration counts, content status/type/Doctor breakdowns, CSV escaping, and export authorization.
- After the Phase 13 migration is approved and applied, verify notification insertion for registration, appointment creation/status transitions, content publication, and access grants. Check owner-only list/read/delete and repeat event delivery for idempotency.
- With existing authorized roles, test 401/403 behavior through direct API requests, visibility management permission checks, expired JWT redirect, logout, session expiry, and file range/download authorization.
- Confirm logs contain no credentials or patient health information. Backup restoration requires a separate approved recovery exercise and was not tested here.

## Current verification limits

No application runtime, API endpoint, live SQL Server, actual account, production host, external mail service, backup restoration, or performance benchmark was exercised as part of this change. The checked-in setup SQL was inspected only; no SQL was executed. Notification writes are best-effort after the primary operation commits; a missing notification table is logged, the main operation continues, and the notification is not automatically retried. A transactional outbox/retry mechanism remains a production reliability improvement. The migration default keeps all profiles private; reviewing and opting in actual profiles remains a manual, authorized operation after approval.
