# Physical manipulation safety

The original hand, movement controller, collision checks and native player Wire Tool perform both board levels' copper routing. Each route reserves only the selected live board endpoints and releases ownership through the existing tool path. Isolated board execution checks the active level, approved exact revision, engineering mode and native bench state before starting another action.

The existing safe retraction lifts from the seated pad before withdrawal and checks the arm trajectory against surrounding geometry. The retained Level 48 replay recorded zero tabletop penetrations in 1,100 samples across its 13 wires, including the grounded wire-7 operation. [Level 48 replay](Evidence/v212-level48-safe.txt)

The retained Level 99 and 100 copper replays confirmed 83 and 93 individual native attachments with original-hand withdrawal. The authored fit, solder and via controls use the service panel. Physical approaches to loose stock, solder contacts and via tooling still require corresponding interactables. [Level 99 copper](Evidence/v212-board99-physical-copper.txt) · [Level 100 copper](Evidence/v212-board100-physical-copper.txt)

The board copper action now permits up to 25% faster grounded travel and free original-hand travel between contacts. The maximum per-frame arm travel, measured insertion strokes, native grip-settling check, release lift, retraction speed and collision probes retain their existing limits. The speed applies only while the board route lease is active.

In Level 100, all 93 connections registered on the ground 379.2 seconds after the command. The replay verified 93 complete retractions, zero tabletop penetrations in 4,196 samples, and idle native tools before powering the board. [Faster Level 100 replay](Evidence/v213-board100-commissioning.txt)

The current Level 48 regression confirmed that its 13 original-hand native connections and machine operations still reach official 6/6. Wire 7 used grounded contact. The original arm completed 13 withdrawals in 1,004 measured samples with zero tabletop penetrations. [Level 48 regression](Evidence/v213-level48-safe.txt)
