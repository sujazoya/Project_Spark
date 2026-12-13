# V13 workbook and runtime field mapping

| Source | Implemented handling |
| --- | --- |
| Game_Config revision and TTL | Stable review time per OAuth session and revision. Signed policy with bounded TTL. Client checks replay, conflicts, and expiry. Rollback is a higher reviewed revision. |
| Game_Config minimum and recommended version | Installed Android version code drives the staging update advisory. |
| Game_Config maintenance | Staging MainMenu advisory. Existing ad and store restrictions apply in the active staging context. |
| Game_Config hideAds | Existing ad policy and isolated sample ad adapter apply a restrictive guard. Local consent, pacing, eligibility and sample ID rules retain authority. |
| Game_Config hideStore | Restricts the existing commerce preview. Checkout and entitlements stay with the existing provider and Guardian. |
| Game_Config hideRanks | Restricts opening the native leaderboards path. |
| Game_Config hideTelemetry | Available as a restrictive policy field. No live telemetry collection is activated by the client. |
| Notices and Live_Events | Signed schedule and announcement metadata. In-app announcement and event buttons resolve signed active records with the same ID. |
| Content | Signed identifier, SHA-256 and byte length metadata. No downloadable content catalog is attached. |
| Notification_Settings and Notification_Campaigns | Signed global and per-campaign switches, title and body, delivery mode, time window, maximum version code, up to two editable action labels and local duplicate prevention. |
| Notification actions | Update and Rate open the fixed Spark Play listing. Open Game keeps or returns focus to the app. Yes and No record a local choice. Later delays in-app presentation and suppresses new native deliveries during the snooze window. Dismiss closes the presentation. Event and announcement details are in-app only. |
| Advertising | Individual IDs, native monetization, placements and pacing rows remain draft-only. Five official sample formats are available in the gated device lab. Game_Config hideAds and maintenance drive the signed restrictions. |
| Notifications, App_Updates, Maintenance | Draft or explanatory rows. Use the signed Game_Config and Notification_* sheets for supported behavior. |
| Commerce, Campaign, Achievements and Leaderboards | Draft and catalog data. Spreadsheet edits have no authority to grant ownership, unlock a level, record a score or change a balance. |
| Spark_Inbox, Spark_Outbox and Spark_Diagnostics_V11 | Existing CSV and authenticated authorization flows retained. These can use a separate spreadsheet. |
| Audit_Log and Read_Me | Reference and operator documentation. |
| Images, custom icon assets, targeting segments | Built-in native icon and single-device delivery are prepared. Signed custom images, campaign segment dispatch and downloadable content remain unbound. |
