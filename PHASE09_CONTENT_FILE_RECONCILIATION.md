# Phase 09 content file reconciliation runbook

The API's authenticated `GET /api/doctor-contents/storage/orphan-candidates` endpoint is a read-only diagnostic for active Super Admins. It reads active local storage keys from the existing `MediConnect_DB` connection and scans the configured content root. It reports only files older than 24 hours that are not referenced by any non-deleted content/file row. It never deletes or moves files and omits `.tmp` files.

Manual recovery procedure:

1. Review the candidate storage keys, size, and last-modified time from the endpoint output.
2. Confirm the application is not in the middle of an upload and export/retain the report for audit.
3. Before any removal, query the production database read-only for the exact `StorageKey` across all `ContentFiles` rows and confirm no row references it, including soft-deleted rows. Also check that no storage key maps to the same physical path under a different spelling/case.
4. Have an operator with storage access inspect the file and confirm it is within the configured content root. Move confirmed orphans to a separately controlled quarantine location first; do not bulk-delete based solely on the report.
5. Re-run the report after the quarantine period. Permanently remove a quarantined file only under the normal production change/retention approval process.

The endpoint’s active-row filter prevents it from reporting files that are still used by active content. Soft-deleted rows may be reported after 24 hours, so the manual all-row check is mandatory before cleanup. This report endpoint was not invoked during implementation; no configured storage directory was scanned or changed.

## Signature validation limitation

Magic-byte checks establish that the file begins with a supported container signature; they do not prove the entire payload is well-formed, safe to decode, or free of malware. WebM validation confirms a bounded EBML header, EBML version, and the exact `webm` DocType, but does not parse or validate media clusters, codecs, duration, or trailing data. Container signatures can be forged, so uploads still require normal size limits and safe downstream decoding; use malware scanning or sandboxed media processing where the deployment requires stronger assurance.
