# Level 96 result

The initial Unity replay reproduced the W010 back withdrawal stop after the native tool attached the cable. The next replay verified emergency cancellation and pause. It still stopped at W010 back after a legitimate native attachment while hovering.

The second run measured `0.0000 m` grip error and a `1.027 m` cable path for W010 front. The retraction audit recorded 11 completed withdrawals, 1,239 tabletop samples, zero penetrations, and `0.0701 m` minimum clearance. The back retraction remained in recovery. A `0.0220 m` probe reported a breadboard obstruction from `(0.818, 0.814, -0.878)` toward `(0.837, 0.789, -0.825)`.

The subsequent v27 change checks the original arm's recovery pose during both grounded and hover stance selection and attempts synchronized wrist and elbow recovery from the initial release pose.

[Baseline replay](Level96_Baseline_PlayMode.txt) · [Interruption and recovery replay](Level96_Recovery_PlayMode.txt) · [Latest replay](Level96_PlayMode.txt)
