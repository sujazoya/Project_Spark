# Flying Robo model assembly

The migration uses the installed v4 GLB conversion and its Unity OBJ imports. The existing Prefab Assembler places shoulder pivots at the imported sockets and creates nine segment pivots, five digit groups per side and visual pinch locators. The model prefab is saved only when every listed mesh and required rig pivot resolves.

[Unity assembly evidence](AssemblyEvidence.txt)

Unity resolved **248/248 imported meshes** with zero missing assets and saved the visible model and staged campaign prefabs. Their authored hierarchies retain nine arm sections and five digit groups per side.

The installed GLB SHA-256 matched the model manifest. The promoted model was visible in Unity's Scene view during native Level 98 wiring.

The visual upgrade applies a navy glass display to the original visor mesh. It uses cyan eye arcs, a speech waveform and soft reflections. Derived ceramic, graphite, alloy and optical finishes retain the imported source materials. The halo and shoulder inserts use cyan illumination. The native flight state drives a layered glow below the authored exhaust port.

Unity rendered the production visual model with sample speech and flight lighting in an isolated preview scene. [Flying Robo visual preview](FlyingRobo_VisualPreview.png)

On Android, the visual rig omits per-part arm shadows while retaining the body shadows and all geometry. Edit Mode applied the mobile setting to an isolated copy and reduced shadow casters from 248 to 104. Hardware rendering and frame time remain unmeasured. [Unity assembly evidence](AssemblyEvidence.txt)
