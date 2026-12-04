# Nexus monitor acceptance checklist

Run in the actual Project Spark Unity Editor after import. Record pass/fail and attach the console stack trace for any failure. These tests have not been executed in Unity.

- [ ] Import source with no C# compiler errors. Verify the screen shader has no compiler errors.
- [ ] Run the generator twice; generated assets are created once and user modifications are preserved.
- [ ] Overlay monitor in an actual level scene: header, navigation, all panels, text and icons align at 1920×1080 and 1280×720; no clipped critical readings.
- [ ] World-space monitor: event camera and raycast interaction work; UI focus does not inadvertently move the game camera.
- [ ] Start level: current ID, title and description agree with the manager. Before a valid electrical evaluation, the monitor says waiting and displays dashes, not fabricated zeroes.
- [ ] Change actual circuit topology: monitor terminal map changes; dirty evaluator values are hidden until current.
- [ ] Enable power and close a real return path: integrity panel agrees with the manager.
- [ ] Compare all three live numbers with `ValidationResult` in the debugger; compare individual target rows with `TargetResults`.
- [ ] Trigger real level faults in a safe in-game test; display matches the authoritative fault result. Resolve and ensure status recovers.
- [ ] Observe live traces for more than 30 seconds; verify scale labels, hold/resume, real samples, and gaps during invalid/hidden periods.
- [ ] Complete level, fail level, reset and change levels. Verify target states and stale history are not carried into a different level. Reset within the same level intentionally remains in the session history.
- [ ] Verify all seven navigation destinations, scrolling, brightness, clock toggle, reduced motion, graph hold, collapse, close and reopen.
- [ ] Connect Spark AI UnityEvent to existing panel; verify it opens without adding a new AI subsystem.
- [ ] Test missing manager and late manager creation; bind manually if multiple managers exist.
- [ ] Profile CPU/GPU, Canvas rebuilds and GC allocations on desktop and mobile before release.


## V3 visual and interaction checks (run in Unity)
- Verify 4K bezel imports, chip artwork appears, and all labels fit at 1920x1080 and scaled resolutions.
- Connect/disconnect existing game wires; raised terminal map changes; verify highlights disappear when evaluation becomes unavailable.
- Cycle 10/30/60-second graph windows and switch LANES/OVERLAY. Verify separate scales and correct time labels.
- Hold and resume; check that gaps in sampling are not drawn as continuous traces.
- Verify completed objectives are green, pending objectives neutral.
- Enable reduced motion; moving rail, terminal activity, sweep and ring motion stop, while readings remain live.
- Confirm the screen overlay does not intercept input. Close/reopen and switch levels repeatedly.
- Test mobile and desktop GPU cost in Profiler; native Shader Graph, VFX Graph and actual 3D component rendering are not included.
