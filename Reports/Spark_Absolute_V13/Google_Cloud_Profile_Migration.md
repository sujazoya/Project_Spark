# Google Cloud profile migration

Verified 13 December 2026 (IST).

## Active V13 configuration

- Master Handler Pro 13.0.2.0 is using control workbook `18vz0LG4jzPDL94Aji-ye2T4vVJ7uPVR7vBY1eIaWPew`. The same ID is saved in the desktop application’s local settings. The live panel showed read authorization, a 60-second polling interval and successive successful checks at 15:10:38 and 15:14:38, reporting no changes.
- Google Cloud lists the Desktop client **SPARK Master Handler V13** under `spark-global-services`. Its client ID matches the new local Desktop OAuth JSON exactly. Google Account shows an existing **SPARK Master Handler** Sheets read grant for `nuridagames@gmail.com`. Google Sheets lists that account as the sole owner of the restricted workbook the Handler successfully reads. The Handler does not surface the running token’s client or principal, so this is verification from Google Cloud, Google Account and access to the restricted workbook.
- The scoped active source and settings search found no references to either superseded V13 workbook ID and no OAuth credential fields in the Handler settings. The V8 inbox/outbox remains an explicit, separate workflow. The old V11 OAuth file is retained locally as an archive. No Google grant was revoked and no credential material was put in this report.

## Workbook comparison

Compared local XLSX exports of the previous and current native Google Sheets. All 19 tab names, their order, and their authored cell values and formulas match. There were zero missing, added or changed cells across the 19 worksheets. The workbook ownership and access controls were verified in Google Sheets.

Game_Config, Notices, Live_Events, Content, Advertising, Notifications, App_Updates, Commerce, Maintenance, Campaign, Achievements, Leaderboards, Spark_Inbox, Spark_Outbox, Spark_Diagnostics_V11, Audit_Log, Read_Me, Notification_Settings, Notification_Campaigns.

| Control workbook export | SHA-256 |
| --- | --- |
| Current | `10addcf2726bf2b41df15c19351b704419062531c42f9c48a06366434f79038e` |
| Previous | `1e9e3e14950587024a0328bb75ed37b373a1752fff6d92fe969b4bad1628c730` |

## V11 diagnostics

- The separate migrated diagnostics workbook is `1XcFkLn05-3jSdZR4irDUmC-maqIxQOIsLaAexI56Gqs`. Its dedicated tab and header match the previous standalone workbook export. The existing 52-row batch is identical and passes the native V11 schema and content-digest validator. The V13 workbook’s own V11 tab is header-only and is separate from the diagnostic history.
- The standalone copy has a grid extending past H. The installed Handler’s equality check rejects such a grid. The Handler source now accepts a wider tab, validates the entire tab and still appends exclusively to A:H. Any data beyond H, malformed batches and duplicate batch conflicts are rejected. Tests cover wider-grid readback, duplicate no-op and rejection of foreign data. The full Handler suite passed **159/159**.
- The local installation and source now save separate control and diagnostics workbook selections. The verified diagnostics ID was saved alongside the control ID. The settings contain no OAuth fields. The candidate passed the isolated Electron 45.6.2 smoke test, including diagnostics selection, secure UI reload, and disabled diagnostic writes without write authorization. The four patched installed resources match the candidate hashes. Backups precede the changes.
- The running Handler’s read-only session was preserved. The installed files take effect at the next normal launch, when the application requires a new session authorization. Live diagnostic append and readback remain unverified because the active session is read-only. Both Google workbooks were compared without writes.
- At the subsequent normal launch at 15:40 IST, both migrated destinations loaded. The application showed the 52-row diagnostics batch and disabled remote sync while disconnected. The installed sync module returned `ALREADY_SYNCED` in a local replay of the existing batch with the widened grid. No Google write was attempted.

## Staging release isolation

- The existing Windows PowerShell 5.1 preflight verified the exact approved revision 2 review digest `2405194d597ae03ee641f4cf4f11b3565b13b4b1e3dcd9d5d0ced56f10abdc09` against both signed live HTTPS baselines. It returned `WAITING_FOR_WINDOW`. The approved window remains 14 December 2026 10:00 AM to 15 December 2026 10:00 AM IST on `project-spark-v13-staging`.
- The actual Hosting predeploy verifier rejected the exact signed revision 1 feeds as already hosted. Its live comparison also rejects lower and same-revision conflicting candidates. The workbook’s revision 1 rows remain for historical parity. Polling only produces reviewable drafts.
- No changes to Firebase, AdMob, legal Hosting, the staging schedule or production game configuration. No billing changes and no Android build.
