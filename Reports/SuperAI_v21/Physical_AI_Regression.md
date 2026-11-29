# Super AI v21 physical AI regression

The recovered Level 48 Play Mode run and the v21 rerun used the exact Spark Live command "hey Spark draw current level." Level 48 is a draft. The fixture uses a temporary in-memory reviewed plan for controlled verification and leaves the production draft unchanged.

## Wire 7

The authored pair is SENSOR_SIGNAL to CTRL_MARK_IN. Both runs registered it through the native circuit. In the final v21 replay, the character began pre-insertion on the ground at approximately (-1.587, 0.743, -1.171). The original hand closed an initial 6.6824 m fingertip gap to 0.0000 m at the sampled attachment, with the native preview active before registration. The target was (1.4649, 1.1468, -6.1573). [Final Level 48 motion trace](Evidence/v21-level48.txt)

The bridge now budgets contact by gap and effective configured speed using the actual capped pose time applied to the arm. Slow frames and motion stalls are separate states. Existing clearance and tolerance rules remain in effect. The phase trace records data rather than substituting preview or wrist location for fingertips.

## Scope of verification

- Native graph checks determine whether each link was committed.
- The fixture drives the Level 48 machine's native power, calibration, speed and diagnostic controls after wiring. It uses the official evaluator to observe each objective.
- The Level 48 trace shows a mixture of ground and flight on the full sequence. The planner records rejected Pin-layer positions and used the available flight approach for the final pair. Wire 7 completed on the ground.
- An earlier replay ended during an Editor domain reload. It reached wire 3 and is recorded separately from the completed run. [Interrupted attempt](Evidence/Level48InterruptedByReload.txt)

## v21.1

The first autonomous replay found a wrist clearance failure on wire 7. The runtime now takes a checked radial step outward when the changing grip offset puts the wrist inside the preferred shoulder margin. The final replay registered all 13 links. Signal cable 7 was inserted with grounded feet and a sampled 0.0000 m fingertip gap, then confirmed by the native circuit graph. The trace also caught a below-table wrist position during retraction after that cable. Contact and registration are verified. Retraction clearance needs a separate repair and verification. [Initial failure](Evidence/v211-level48-wire7-clearance.txt) · [Completed replay](Evidence/v211-level48-auto.txt)
- Baseline and updated stage data are under Evidence. The tests do not certify connector mesh clearance for all terminal shapes or their on-device frame behavior.
