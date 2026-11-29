# Board checkpoint isolation and resume

Levels 99 and 100 retain the existing production PlayerPrefs keys and serialized checkpoint format. Each registered Editor replay takes a presence and SHA-256 snapshot of its board key, then reads and writes only that board's temporary Unity Editor session storage. The test's Resume control reads the same temporary data. Edit Mode cleanup discards the fixture data and compares the persistent snapshot. An empty saved value stays distinguishable from an absent key.

Both native Unity acceptance runs saved after their first solder operation, resumed through the native control, reached 6/6 in the live level manager and returned to Edit Mode with persistent checkpoint presence and digest unchanged. [Level 99](Evidence/v213-board99-checkpoint.txt) · [Level 100](Evidence/v213-board100-checkpoint.txt)

Two interrupted v21.2 fixtures preceded this isolation. Their test-entry checkpoint values are unavailable. Current player saves were preserved. [Level 99 interruption](Evidence/v212-board99-physical-interrupted.txt) · [Level 100 interruption](Evidence/v212-board100-physical-batch-interrupted.txt)

The Level 100 isolated Engineering Control procedure validates the active board, authored revision, engineering mode and open bench. It reads solder contact closure, via conductance and exact native circuit connections before selecting work. In Unity, a pause after the first attachment released the hand and tool before resuming. A second command reconciled all 253 actions and produced no duplicate joints, vias or connections. Powered continuation after a scene reload still requires Play Mode verification. [Level 100 isolated replay](Evidence/v213-board100-auto.txt)

The complete Level 100 commissioning replay repeated the temporary checkpoint comparison after completing all six objectives. It returned to Edit Mode with the persistent player checkpoint presence and digest unchanged. [Full commissioning replay](Evidence/v213-board100-commissioning.txt)
