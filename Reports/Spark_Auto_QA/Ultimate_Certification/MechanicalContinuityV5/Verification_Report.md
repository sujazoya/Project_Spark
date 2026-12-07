# Mechanical Hand Continuity V5 verification

Unity compiled the four exact installed package files and the Editor verification tools. The two persisted switches in MainMenu are enabled.

## Unity solver probe

| Variant | Frames over 45° | Peak continuing swing | Maximum endpoint error | Blocked frames |
| --- | ---: | ---: | ---: | ---: |
| Baseline | 22/360 | 104.156° | 0.463 mm | 0 |
| V5 | 0/360 | 43.580° | 0.482 mm | 0 |

The C# solver replay reused the same synthetic reach trajectory, with the world collision mask disabled. Both variants had 32 deployment transitions and 3,820 continuing link samples. [Solver data](V5_Solver_Probe_20261207_025614_455/solver_frames.csv) · [Probe summary](V5_Solver_Probe_20261207_025614_455/Summary.txt)

## Native regression

The existing isolated cooperative fixture passed for two-hand lift, rotation, placement, cancellation and retraction. [Log](Cooperative_Regression.txt) · [Recording](Cooperative_Native_Regression.mp4)

## Matched Level 21 player replay

### Baseline

Temporary switches False/False. Resistor_1 kΩ. Direct3D12. [Configuration](Matched_20261207_025706_685/Baseline/20261207_025707_093_18d864/Match_Configuration.json) · [Stage report](Matched_20261207_025706_685/Baseline/20261207_025707_093_18d864/report.json)

- Left native hand · **Passed** · continuing-link turns over 45° in 16/29 sampled frames · peak 138.0°. [Geometry](Matched_20261207_025706_685/Baseline/20261207_025707_093_18d864/01-native-geometry.csv). [Recording](Matched_20261207_025706_685/Baseline/20261207_025707_093_18d864/01-native-motion.mp4).
- Right native hand · **Passed** · continuing-link turns over 45° in 16/30 sampled frames · peak 132.4°. [Geometry](Matched_20261207_025706_685/Baseline/20261207_025707_093_18d864/02-native-geometry.csv). [Recording](Matched_20261207_025706_685/Baseline/20261207_025707_093_18d864/02-native-motion.mp4).
- Dual native hand · **Passed** · continuing-link turns over 45° in 38/62 sampled frames · peak 137.1°. [Geometry](Matched_20261207_025706_685/Baseline/20261207_025707_093_18d864/03-native-geometry.csv). [Recording](Matched_20261207_025706_685/Baseline/20261207_025707_093_18d864/03-native-motion.mp4).

### V5

Temporary switches True/True. Resistor_1 kΩ. Direct3D12. [Configuration](Matched_20261207_025706_685/V5/20261207_025906_019_8bfc87/Match_Configuration.json) · [Stage report](Matched_20261207_025706_685/V5/20261207_025906_019_8bfc87/report.json)

- Left native hand · **Passed** · continuing-link turns over 45° in 2/30 sampled frames · peak 137.6°. [Geometry](Matched_20261207_025706_685/V5/20261207_025906_019_8bfc87/01-native-geometry.csv). [Recording](Matched_20261207_025706_685/V5/20261207_025906_019_8bfc87/01-native-motion.mp4).
- Right native hand · **Passed** · continuing-link turns over 45° in 2/30 sampled frames · peak 96.5°. [Geometry](Matched_20261207_025706_685/V5/20261207_025906_019_8bfc87/02-native-geometry.csv). [Recording](Matched_20261207_025706_685/V5/20261207_025906_019_8bfc87/02-native-motion.mp4).
- Dual native hand · **Passed** · continuing-link turns over 45° in 5/61 sampled frames · peak 109.5°. [Geometry](Matched_20261207_025706_685/V5/20261207_025906_019_8bfc87/03-native-geometry.csv). [Recording](Matched_20261207_025706_685/V5/20261207_025906_019_8bfc87/03-native-motion.mp4).

## Open checks

The historical 129.3°, 141.6° and 119.7° readings are useful context. Compare the new Baseline and V5 traces at matched frame pacing before accepting the change. Geometry samples come from the existing QA sampling loop and may skip rendered frames. Native mesh intersections and animation timing require visual review. Dedicated runtime solver CPU profiling and the full idle/Joker/flight regression remain separate. Level 21 production wiring still requires a reviewed plan.
