# Numerical and routing tests

The actual Unity Play Mode C# implementations passed **71/71** built-in assertions.

| Suite | Result | Route |
| --- | --- | --- |
| GENESIS | 6/6 | Live and NEXUS |
| INFINITY | 10/10 | Live and NEXUS |
| TRANSCENDENCE | 11/11 | Live and NEXUS |
| ARCHITECT | 8/8 | Same installed model invoked by the ARC LAB Self test button |
| PHOENIX | 10/10 | Live and NEXUS |
| CREATOR | 16/16 | Live and NEXUS |
| OMNIPOTENCE | 10/10 | Live and NEXUS routing assertions |

The suites cover analytical dividers and bridges, diode and transistor approximations, transient and AC behavior, circuit net validation, source shorts, floating networks, invalid design inputs, design ranking, and fusion goal mapping. Fusion mapping assertions do not verify physical execution. V12 evidence separately covers KCL, power conservation, overflow, zero source and three persistence round trips, using the same installed model families. V19 runtime assertions track fusion and native operations independently.

[Exact Unity output](Evidence/Unity_PlayMode.txt)

