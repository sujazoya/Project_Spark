# Unity test results

See the assembly and native smoke evidence for the verified model count, serialized rig checks, flight, native tool registration and official evaluator outcome. Production promotion requires the smoke gate and a completed return to Edit Mode.

[Assembly evidence](AssemblyEvidence.txt) · [Native smoke evidence](NativeToolSmoke.txt)

Unity 6.3.19f1 compiled the runtime and Editor assemblies. The initial landing fixture returned to Edit Mode without promotion when it could not confirm NavMesh ownership. After preparation through the existing Workbench Navigation API, the isolated replay passed flight, native wiring, evaluator and checkpoint checks. The importer resolved the promoted prefab and the MainMenu scene matched its backup hash.

The subsequent fresh MainMenu run loaded the promoted Flying Robo with one Executive and the original model renderers hidden. Playback through the existing speech provider drove the mouth. Spark Live emergency stop released unfinished native-tool custody, rejected a restart while latched and resumed after original-arm recovery. Pause waited for the original hand to withdraw, and resume continued the native procedure. [Fresh MainMenu and Level 96 evidence](flying-robo-v5-board96.txt)

Level 98 resolved an exact temporary Factory review for 235 authored actions. It registered 49 original-hand routes, including grounded W029 and W034, and reached W050. The original arm completed 49 withdrawals with zero tabletop penetrations across 1,834 samples. Both targeted board runs preserved their checkpoint digests. [Level 98 evidence](flying-robo-v5-board98.txt)

The focused Level 91 replay exercised both grounded and airborne construction in the same session. It stopped with 17 native registrations after W017 attached in flight and the original hand returned to rest. The campaign checkpoint matched after the replay. [Level 91 replay summary](AirborneNativeSmoke.txt)

The upgraded visual passed the promotion smoke again. Native takeoff activated the exhaust and landing faded it. The approved Level 1 route registered 3/3 native wires and the evaluator recorded 1/1. [Final promotion evidence](NativeToolSmoke.txt)

After the final visor polish, Unity compiled the Editor tooling and rendered the updated URP model. A fresh Play Mode run entered through Bootstrap and confirmed that live synthesized speech drove the new waveform. Switching Level 2 → 91 → 2 retained the same Executive, native player tool, visual rig, original hand bindings and campaign checkpoint. [Final Play Mode evidence](LevelTransitions.txt)
