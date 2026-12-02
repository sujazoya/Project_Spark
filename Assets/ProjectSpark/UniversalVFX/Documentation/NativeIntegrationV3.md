# Native Integration V3

This is a cumulative V1/V2 upgrade built from the supplied Scripts(3).zip. The archive is a scripts subtree, not the complete project (no ProjectSettings, Packages manifest, production scene set, or Unity executable). The new typed adapters are outside the UniversalVFX runtime asmdef because the inspected native classes live in the default assembly. The native scripts themselves are not copied or edited.

## Setup
1. Close Unity. Run Install.ps1 with your real project root. V1/V2 original hashes are accepted; modified files are protected.
2. Open Unity. Resolve all Console compilation errors before proceeding.
3. Open the actual gameplay scene. Tools > Project Spark > Universal VFX > Native Integration V3. Generate assets, configure typed integration, audit. The wizard fills unique references and retains existing assignments; ambiguous ones stay unassigned. Do not run the old V1 Configure Current Scene afterward (it can restore the reflection adapter).
4. Set mission, measurement, teaching, and AI world anchors explicitly, and enable desired optional channels. Assign existing SparkVFXVoiceBars only if desired; the native character's amplitude is sampled at 20 Hz. Enable extra wire overlays only after checking the existing native glow and set endpoint tolerance to the real connector geometry. Save scene manually.
5. Discover existing graph assets; inspect imported references and open them in their respective editors. Legacy graphs are not automatically enabled or duplicated.

## Runtime mappings
- Circuit ConnectionCreated/Removed/Rejected -> terminal pulses.
- SelectionChanged -> select/deselect. ScanCompleted -> scan feedback or verified critical finding cue.
- ReadingProduced and layout multimeter ReadingChanged -> rate-limited valid measurement pulses.
- LevelStarted/Completed/Failed/Reset and layout lifecycle -> mission cues and cleanup.
- StepChanged and AnswerReady -> optional anchored tutorial feedback; character IsTalking/GetVoiceAmplitude -> speech core and voice bars.
- Burn Failed -> optional verified breakdown pulse. The native burn simulation retains ownership; no invented temperature.
- SignalWireCurrentFeedback -> bounded independent overlay following SignalPathMesh.GetRenderedCenterline; verified solver validity and matching connection ID required; orientation checked against native A/B anchors, ambiguous routes skipped. Existing mesh, topology, native glow and feedback untouched.
- Selected component optional current uses TryCalculateComponentCurrent only; native operational Fault drives optional warning.

## Certification checklist
- Verify successful compilation and check the Unity Console after importing generated assets.
- On Level 1, connect and disconnect native wires, reject an invalid connection, and check no connectivity or progression changes caused by VFX.
- Confirm selected component current agrees with the native solver and that failed/dirty solves clear overlays. Check forward/reverse current and ambiguous path endpoints.
- Restart and switch levels repeatedly, including disabled and destroyed targets; ensure no retained event subscriptions or orphan overlays. Do not modify Level 20 for this test.
- Check scan, multimeter, mission, teaching and AI speech events in their actual systems; check old adapter is disabled if duplicate effects are seen.
- Run V2 isolated showcase tests and inspect shader/graph rendering in URP. Profile actual Android device in later authorized testing; no player build here.

## Limitations
Native integration is source-signature matched, not compiled or Play Mode tested. Existing authored graphs are discovered/reused in place, not expanded into the requested full bespoke editable graph library. The complete custom Shader Graph/subgraph and VFX Graph authoring, URP distortion/decal/renderer features, full physical-wire and all-component coverage, and device performance certification remain open. Registry overlay applies to finished SignalPath wires, not every SparkSingleWire cable prefab. No AI state is inferred from dialogue text. No project scenes or native source files overwritten.
