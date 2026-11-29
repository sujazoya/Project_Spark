# Adaptive Body v25 installation audit

MainMenu instantiates the original [Spark AI character prefab](../../Assets/ProjectSpark/SparkV5/Pro/Generated/Spark%20AI.prefab), GUID 261849a58e01d92468ff75380a167c9f. The prefab already contained ten Adaptive Body runtime components. The package contained 11 runtime scripts including its cycle data class, two Editor scripts, and their metadata. The source search found one implementation of each Adaptive Body class. The earlier v24 label was present in the installed controller source.

The separate generated SparkV5Pro prefab also carries the installed package. MainMenu's campaign character was resolved by its scene instance GUID. The separate prefab was outside this replay.

The imported package had blank original-chain references on its prefab. Its installer used a Humanoid Animator or reflection into a rig that initializes in Play Mode. The campaign character uses original named anchors and procedural poses across the existing LODs.

| Subsystem | Installed | Compiles at start | Attached | Integrated at start | Tested at start | Missing work |
| --- | --- | --- | --- | --- | --- | --- |
| Original rig binding | Yes | Yes | Yes | v25 bindings unresolved | Existing native evidence | Bind and verify actual Spark anchors. |
| Telescopic arms | Yes | Yes | Yes | Native executor | Retained board replays | Connect v25 to the existing motion owner. |
| Flexible spine | Yes | Yes | Yes | Disabled | No v25 evidence | Add bounded torso presentation. |
| Shoulder adaptation | Native arm solve | Yes | Yes | Original shoulder and elbow chain | Retained native fixtures | Separate shoulder-girdle adaptation needs rig and test evidence. |
| Full-body IK | Arm and procedural walking | Yes | Yes | Native arm and locomotion | Partial | Whole-body balance and foot IK lack evidence. |
| Precision wrists | Yes | Yes | Yes | Native connector alignment | Retained native fixtures | Verify on v25 path. |
| Finger grip control | Yes | Yes | Yes | Native grip active. Optional v25 driver disabled | Retained native fixtures | Preserve one grip owner at contact. |
| Adaptive stance | Yes | Yes | Yes | Native NavMesh. v25 helper had no caller | Prior W029 stop | Integrate with Native Wire Cinematic. |
| Collision-aware reach | Yes | Yes | Yes | Existing native sweeps | Prior board evidence | Check bounded plans in Unity. |
| Safe withdrawal | Yes | Yes | Yes | Native collision and tabletop checks | W010 back stopped | Test a bounded path around the breadboard. |
| Wire-length validation | Yes | Yes | Yes | Native cable guards. v25 estimate had no caller | Prior W034 stop | Use existing native limits for stance selection. |
| Holographic effects | Yes | Yes | Yes | Native visuals active. Extra v25 pulse disabled | No additional pulse evidence | Preserve existing renderers and materials. |
| Spark Live integration | Yes | Yes | Yes | Native Hub. v25 had no caller | Retained native commands | Observe authorized wire, stock and lever motions. |
| Auto Draw integration | Yes | Yes | Yes | Factory and native Hub | Retained native replays | Retain approval and independent exam restrictions. |
| Emergency recovery | Partial | Yes | Yes | v25 reflection request and timer | No v25 evidence | Confirm actual native arm rest and connect voice stop. |
| Android readiness | Source present | Editor only | Same character | Device unverified | No device evidence | Verify on an Android device. |
