# Collision validation

The native body route checks NavMesh reachability, sweeps rig-derived body probes, and checks continuing ground movement. The native arm checks contact reach along its approach and keeps tabletop clearance during retraction. Paired withdrawal evaluates the elbow, wrist, thumb, and index path and rechecks live steps. The native owner also checks its authored arm colliders against the tabletop.

For a held board lead, the permitted span is the native rest length with the existing extension allowance. The original wrist and fingers stay subject to their reach and collision checks. The cable simulation and the Wire Tool inspect live cable shape before destination attachment. A short lead or a blocked route stops that action and lets the normal recovery path take over.

The sampled withdrawal checks and active-route sweeps provide bounded evidence for those movements. Full limb mesh coverage, tool volume through release, and coverage of changing scene states remain open. See [Level 96](Level96_Result.md) and [Level 98](Level98_Result.md) for the measured results.
