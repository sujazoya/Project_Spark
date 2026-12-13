# Project Spark practical release readiness

This pass starts from the accepted V3.1 checkpoint. Release still requires Smart Build readiness gates, authenticated signing and a physical Android smoke test.

The follow-up fitted the approved TV replacement and resolved the configured keystore location. [Current release blocker report](Final_Release_Blocker_Repair.md)

## Completed gameplay work

- Spark Live now assigns a move or resize gesture to one pointer and one handle. A second finger cannot move the window, resize it, or end the owning finger’s drag. Closing the window or disabling its active handle releases the gesture. The layout is saved once on window disable. [Window source](../../Assets/ProjectSpark/SparkV5/Pro/Integration/SparkLiveAdjustableWindow.cs)
- Unity 6000.3.19f1 reproduced the second-finger resize with the original code and passed seven assertions after the repair. The isolated Edit Mode fixture exercises the production pointer handlers and calls the disable callbacks explicitly. The saved MainMenu matches the accepted V3.1 fingerprint. [Before](Evidence/Practical_SparkLive_Pointer_Before.txt) · [After](Evidence/Practical_SparkLive_Pointer_After.txt)
- Existing evidence covers Level 1 construction and safe withdrawal, native meter readings and switch operation, resistor failure and recycling, progression save and reload, and current evaluator observations across the campaign. The accepted Level 120 changes keep the board, Auto Draw, and Mission controls in separate visible states. [V2 native gameplay](../Spark_Master_Certification/Continuation_V2.md) · [V3.1 Level 120 evidence](../Spark_Master_Certification/Continuation_V3_1/Level120/After-EditMode.txt)
- Existing player-control evidence covers Spark Live, desktop typing, simulated touch card discovery, selected native motion, and command-scoped mode switching. The remaining command assertions and campaign completion replays are outside this practical pass. [Player-control evidence](../Spark_Master_Completion/18_Real_Player_Playability.md)

## Release blockers

| Item | Current observation | Required action |
| --- | --- | --- |
| TV mesh dependency | The approved display is installed. Unity resolved its meshes, materials and both original VFX graphs. | Completed. |
| Android signing | The configured project-relative keystore exists. Two existing copies match it byte for byte. | Verify authenticated signing locally during the authorized release step. |
| Android player interaction | Editor tests exercise the window handlers with simulated pointer data. Physical Android touch, background and resume, audio and microphone behavior remain open. | Once a development build is authorized, run a short device smoke test. |
| Build readiness audit | The saved MainMenu matches the verified V3.1 fingerprint. See the current release blocker report for the latest preflight. | Resolve the reported blockers before authorizing any build. |

[Last Smart Build findings](../SmartBuild_V3/Final_Blockers/Final_Build_Readiness.md) · [Affected VFX prefab](<../../Assets/My_Assets/_Project_Spark/VFX Graph/VFX/sci-fi-TEXTURE/sci-fi-TEXTURE.prefab>)

## Deferred work

- Individual optimization ablations and further Sentinel and AEGIS expansion can wait. The repeated V3.1 controls stayed within 15% on the four flagged metrics. There is no newer timing measurement for the panel changes.
- Remaining AI route coverage and campaign Auto Draw replays can wait for current authorizations. Manual play and existing native outcomes have separate evidence. Level 20 remains protected.
- Level 120 retains open electrical warning follow-up for its continuity-return parts and missing solved-voltage results. The warnings were observed on incomplete circuits. Their impact on a completed, powered board is unresolved.

## Next device check

After a development build is authorized, verify a fresh start and resume, Level 1 touch selection and wiring, gesture cancellation on background and resume, Spark Live interleaved touch gestures, and Level 120 panel ownership on a supported landscape handset. Keep the signed release audit and publication work gated until those results are recorded.
