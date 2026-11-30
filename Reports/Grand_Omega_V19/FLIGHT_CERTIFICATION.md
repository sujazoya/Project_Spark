# Flight certification

Selected flight now requires the selected object to remain current and evaluates a return corridor with the original controller while assessing a candidate pose. The route is revalidated from the actual pose. Landing tries the existing approach routes and one bounded safe-hover recovery if the first route is blocked. Each movement uses the native body sweep and existing reach and NavMesh constraints. Further movement is declined if those conditions fail.

The V12 fixture previously took off and landed in its direct run. Selected flight exceeded hand reach and the breadboard blocked return. A first V19 run accepted a banked pose and reproduced the native mismatch. The change limits manual hover to an upright body pose. In the final Level 2 retest, zero of 5,760 candidate poses passed all current constraints for the selected resistor. Spark stayed in safe hover, then landed through the native controller. Selected flight to this particular resistor remains blocked. Taking off, hovering and landing were verified. Native grounding is restored only after valid landing conditions. Hand contact remains a separate requirement.

Source `Assets/ProjectSpark/SparkV5/Pro/Integration/SparkV5FlightController.cs`, existing `TryApproachRoute`, `RiseToSafeHover` and `ManualLand`. [Banked-pose failure](Evidence/Unity_PlayMode_BankedPose.txt) · [Final flight trace](Evidence/Unity_PlayMode.txt)

