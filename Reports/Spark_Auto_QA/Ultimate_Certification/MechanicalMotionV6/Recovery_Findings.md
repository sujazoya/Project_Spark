# Experimental retraction failure

The matched Unity solver probe uses the installed V5.1 and V6 methods at 30, 60 and 120 FPS. The straight, curved and translated V6 paths all fail to return within 2 mm of rest at each rate. These tests run with external world collision masked out. Their stalls can occur without an authored scene obstruction.

At 30 FPS, the straight path first rejects on frame 401 in both variants. It holds 21 deployed links, 2.825449 m of feed and a final 1.966733 m endpoint gap. The raw samples show the solver retaining the last accepted pose for subsequent requests. The 120 FPS reversal reaches its endpoint after 338 consecutive rejected V6 steps, with eight links still deployed.

`TryAdvancePredictive` depends on `TryAdvanceInspection` for both primary and alternate candidates. Both variants apply the inspection feed constraints and retain the previous accepted pose when no candidate succeeds. The probe records the rejection boundary and observable state. It does not instrument each candidate guard, so the exact rejecting predicate remains undetermined. [First rejected transitions](Retraction_Failure_Transitions.csv)

Both experimental switches are off in the authored scene. Live comparisons for these variants require numerical recovery and verified collar fit first.

## Editor reload interruption

The first independent personality replay was interrupted by script recompilation while the QA runner was using a temporary Input System settings object. The Editor repeatedly failed to restore its Input System state. The QA runner now releases its virtual devices and restores the original settings before assembly reload. The production input settings asset was left intact. [Input System trace](Input_Reload_Editor_Log_Excerpt.txt)

The Editor displayed a dirty-scene prompt after the interruption. A recovery copy was saved separately and its SHA-256 matched the saved MainMenu exactly. The Editor restarted using `-force-d3d11` for the subsequent fixtures. Unity compiled the cleanup and captured the corrected collar views from the saved MainMenu. A second deliberate mid-replay reload was omitted to preserve the regression run.

Editor verification source changes cover the package probe trigger, collar capture and cleanup of replay input. The five package files still match their supplied hashes. [Install verification](Install_Verification.json)
