# Adaptive Mechanical Motion V6 verification

The five installed files match the package hashes. Unity compiled the installed sources and the Editor verification fixtures. Saved MainMenu SHA-256 matched before and after verification. Existing V5 remains enabled. Both experimental switches are off in the saved scene.

## Unity C# solver comparison

| FPS | Variant | Route | Rejected / frames | Longest rejection run | Max reach m | Final rest gap m | Final links | Solver p95 ms |
| ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 30 | V51 | straight | 320/720 | 320 | 2.850 | 1.9667 | 21 | 6.574 |
| 30 | V6 | straight | 320/720 | 320 | 2.850 | 1.9667 | 21 | 13.200 |
| 30 | V51 | curved | 307/720 | 307 | 2.850 | 1.8060 | 21 | 6.696 |
| 30 | V6 | curved | 306/720 | 306 | 2.850 | 1.8034 | 21 | 13.405 |
| 30 | V51 | translated | 305/720 | 305 | 2.850 | 1.7945 | 21 | 6.739 |
| 30 | V6 | translated | 305/720 | 305 | 2.850 | 1.7945 | 21 | 12.995 |
| 30 | V51 | reversal | 0/720 | 0 | 2.850 | 0.0000 | 5 | 0.758 |
| 30 | V6 | reversal | 0/720 | 0 | 2.850 | 0.0000 | 5 | 0.861 |
| 60 | V51 | straight | 493/1440 | 493 | 2.850 | 0.9906 | 13 | 3.055 |
| 60 | V6 | straight | 492/1440 | 492 | 2.850 | 0.9888 | 13 | 5.796 |
| 60 | V51 | curved | 754/1440 | 754 | 2.850 | 2.4851 | 21 | 6.293 |
| 60 | V6 | curved | 530/1440 | 530 | 2.850 | 1.2437 | 21 | 12.713 |
| 60 | V51 | translated | 754/1440 | 754 | 2.850 | 2.4895 | 21 | 6.124 |
| 60 | V6 | translated | 476/1440 | 476 | 2.850 | 0.8954 | 21 | 11.791 |
| 60 | V51 | reversal | 0/1440 | 0 | 2.850 | 0.0000 | 4 | 0.757 |
| 60 | V6 | reversal | 0/1440 | 0 | 2.850 | 0.0000 | 4 | 0.821 |
| 120 | V51 | straight | 1345/2880 | 1345 | 2.850 | 2.1399 | 19 | 5.589 |
| 120 | V6 | straight | 1345/2880 | 1345 | 2.850 | 2.1399 | 19 | 12.080 |
| 120 | V51 | curved | 942/2880 | 942 | 2.850 | 0.8475 | 21 | 5.623 |
| 120 | V6 | curved | 942/2880 | 942 | 2.850 | 0.8475 | 21 | 10.938 |
| 120 | V51 | translated | 838/2880 | 838 | 2.850 | 0.5461 | 21 | 4.452 |
| 120 | V6 | translated | 838/2880 | 838 | 2.850 | 0.5461 | 21 | 8.542 |
| 120 | V51 | reversal | 950/2880 | 612 | 2.850 | 0.3092 | 8 | 1.351 |
| 120 | V6 | reversal | 338/2880 | 338 | 2.850 | 0.0000 | 8 | 2.029 |

**Failed** · 19/24 scenarios exceeded the recovery, reach, mutation or turn criteria. The synthetic solver ran without world colliders. Rejected poses retained measured state. Lower rotation counts during stalled retraction cannot establish improved animation.

At 30 FPS the three failing V6 paths stop at 21 deployed links and reject every subsequent step. At 60 and 120 FPS, failures also occur at different deployed counts. The 120 FPS reversal recovered its endpoint after 338 consecutive rejected steps, with eight links still deployed. [First rejected transitions](Retraction_Failure_Transitions.csv).
- [Probe results](Probe_20261207_033511_037/Summary.txt) · [raw frame CSV](Probe_20261207_033511_037/Frames.csv).
- [Probe results](Probe_20261207_033530_669/Summary.txt) · [raw frame CSV](Probe_20261207_033530_669/Frames.csv).
- [Probe results](Probe_20261207_033558_550/Summary.txt) · [raw frame CSV](Probe_20261207_033558_550/Frames.csv).

[Solver rejection and Editor recovery findings](Recovery_Findings.md).

## Original shoulder collar review

Captured 40 actual Unity stills across 10 exposure poses. The rigid clone uses the original link mesh and material. [Exposure measurements](Collar_Fit_20261207_035303_444/Collar_Exposure.csv).
[Visual findings](Collar_Visual_Findings.md).
- [Left collar review](Collar_Fit_20261207_035303_444/L-Collar-Review.jpg).
- [Right collar review](Collar_Fit_20261207_035303_444/R-Collar-Review.jpg).

## Gameplay and regression

The retained Level 21 comparison completed six user-confirmed native cycles and recorded a reduction from 70 to 9 sampled frames with a continuing-link turn over 45° when V5 was enabled. [Prior V5 comparison](../MechanicalContinuityV5/Verification_Report.md).
- cooperativeProductionV5 · **Passed**. [Play Mode log](cooperative-Verification.txt).
- groundAirJokerAndSpeech · **Passed**. [Play Mode log](V5-Mode-Personality-Verification.txt).
- selectedFlightAndLanding · **Passed**. [Play Mode log](V5-Mode-Landing-Verification.txt).

[Production V5 runtime results and recordings](V5_Runtime_Evidence.md).

The V5.1 and V6 live variants remain blocked by the synthetic retraction failures. No new hand confirmation was submitted for either experiment. Existing V5 player-confirmed evidence is retained. Native live solver CPU, reactive obstacle recovery and permanent enablement remain unverified. Production wiring requires a valid reviewed plan.
