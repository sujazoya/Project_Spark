# Unity test results

The open Unity `6000.3.19f1` DX12 editor compiled both `Assembly-CSharp` and `Assembly-CSharp-Editor` and reloaded the assemblies on 29 November 2026. The verification harness entered MainMenu Play Mode and exercised the bound native gameplay systems. The tool used the existing board-checkpoint fixture and discarded its isolated data after each board replay.

| Verification | Evidence |
| --- | --- |
| Original character rig | The focused MainMenu run resolved both original wrist, elbow, shoulder and grip chains, the body and head anchors, and one native arm owner. It rejected unauthorized motion and span overrun, and cleared the emergency latch through Spark Live after rest. |
| Spark Live stop and recovery | During the first uncommitted Level 96 cable, `stop` released the player Wire Tool and board custody. A restart was rejected while latched. The original arms returned to rest, then `return to idle` let the reviewed procedure restart. |
| Pause and resume | The active Level 96 cable finished and the original arm withdrew before pause. The tool and route custody were clear at the paused boundary. Resume rechecked the current context and continued. |
| Auto Draw Factory and native verification | Level 98 rejected production Auto without a review. The temporary Factory review resolved the authored actions and dispatched through Spark Live, the Hub and the player's Wire Tool. W029 and W034 registered while grounded. |
| Player board checkpoints | Presence and digest matched before and after the isolated Level 96 and Level 98 runs. |

[Focused body Play Mode run](AdaptiveBody_PlayMode.txt) · [Level 96](Level96_Result.md) · [Level 98](Level98_Result.md)

The project reported existing legacy Input API exceptions from the scanner scripts in MainMenu. The focused board measurements above come from the native tool, physics, and level fixtures. Android hardware, visual quality across devices, and standalone player builds were outside the verification run.
