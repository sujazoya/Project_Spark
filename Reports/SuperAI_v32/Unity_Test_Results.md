# Unity verification

The original v32 baseline passed five of six Factory assertions. The stale-review test selected Level 1, whose current layout revision was already blocked. The repaired assertion uses an available exact draft. Eight focused Edit Mode assertions passed on the subsequent run, including the renderer-material and terminal fingerprint checks, and NaN, Infinity and out-of-viewport ray rejection. [Baseline](Evidence/PreChange_EditModeAssertions.txt) · [Current assertions](Evidence/EditModeAssertions.txt)

Unity compiled the native Hub and Editor tooling. The first commissioning attempt called the existing wire-pair resolver for two terminals on the same supply. That resolver correctly refuses same-component wiring. The corrected Hub resolves and verifies each supply terminal individually, and the rerun passed 3/3 original-hand wires and 1/1 on the official evaluator. [First attempt](Evidence/Level_001_Commissioning_FirstAttempt.txt) · [Passing Play Mode rerun](Evidence/Level_001_Commissioning.txt)

Level 2’s safety replay verified native isolation of an initially live supply and two original-hand registrations. Its activation was rejected on the rated direct LED load. Level 98’s revised travel policy restored the W001–W049 registrations and demonstrated 49 safe withdrawals before the W050 obstruction. Both isolated checkpoints matched. [Level 2 safety replay](Evidence/Level_002_20261129T182516011Z.txt) · [Level 98 native board replay](Evidence/Level_098_Board.txt)

The Level 20 layout, definition and draft plan matched their recorded SHA‑256 checksums. Android touch hardware and player builds were outside the run.

The evidence folder records each Play Mode result with native action counts, official objectives and the campaign checkpoint outcome. Production review status is recorded in the campaign CSV. [Campaign coverage](Level_1_to_130_Coverage.csv)
