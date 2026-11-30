# OMEGA numerical test report

The installed C# solvers ran in Unity Play Mode through Spark Live and NEXUS. Each numerical model was isolated from live circuit topology.

| Suite | Pass | Analytical references |
| --- | --- | --- |
| GENESIS | 6/6 | 5 V across 330 Ω and 470 Ω gives 2.9375 V and 6.25 mA. Two 100 Ω parallel legs draw 100 mA and dissipate 0.5 W. Matched bridge gives 0 V differential; swapped branch gives 0.875 V. Zero and negative supplies covered. |
| INFINITY | 10/10 | First-order RC and RL exponential rise and decay, reverse/forward diode behavior, LED example, NPN cutoff and saturation, and freeform resistor networks. |
| TRANSCENDENCE | 11/11 | RC and RL backward-Euler step, negative DC, RC low-pass and RL phase, diode on/off, invalid/floating network handling, and preferred-value RC design. |
| Independent installed-C# checks | 6/6 | 5 V, 300 Ω and 200 Ω divider obeyed KCL and source-versus-resistor power conservation to 1e-10. Also verified zero source, command round-trip recalculation, a floating/singular matrix, a negative component value, and an overflow source literal. |

The additional divider expects 2 V at the output, 10 mA through both resistors and 50 mW of supplied/absorbed power. The direct checks computed both branch currents and power from the installed model output. The fixture also verified three local storage round trips through Live, including TRANSCENDENCE recalculation on restore.

Representative Live and NEXUS cases included AC magnitude and phase, mixed RLC step, piecewise-linear diode DC, RC filter selection around 1 kHz, and finite open and short faults. The fault solver used 100 MΩ for an open and 0.01 Ω for a short. The displayed sampled cursor and diode/transient assumptions are model values separate from native telemetry.

Source anchors are `Assets/ProjectSpark/SparkV5/Pro/Integration/SparkSuperAbilityDirector.cs:818–828, 1156–1173, 1295–1314` and `Assets/ProjectSpark/SparkV5/Pro/Integration/Editor/SparkOmegaAuditVerification.cs`. [Exact C# replies and assertions](Evidence/Unity_PlayMode.txt)

