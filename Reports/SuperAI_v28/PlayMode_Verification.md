# Play Mode verification

Unity 6.3.19f1 compiled and loaded the v28 editor scripts. COMPLETE CAMPAIGN discovered all 130 registrations, reconciled the drafts, passed the Factory Editor safety check and queued Level 21 in MainMenu Play Mode.

| v28 replay | Native result | Official result |
| --- | --- | --- |
| [Level 21](Evidence/v28-stock21.txt) | Six original-hand wires registered while isolated. Spark verified the two authored installed parts and operated the native switch and power supply. Production Auto rejected the unapproved procedure before the test authorization. Campaign checkpoint matched. | **3/3** |
| [Level 97](Evidence/v28-board97.txt) | W001/01, W001/02 and W001/03 registered while grounded. W001/03 attached before D1 blocked withdrawal. The board checkpoint digest matched. | Full completion blocked |

## Retained evidence

| Level | Retained result | Evidence |
| --- | --- | --- |
| 1 | 3/3 native wires and official 1/1 | [v21.3 command replay](../SuperAI_v21/Evidence/v213-level1.txt) |
| 20 | Protected regression baseline with 10/10 wires and official 5/5 | [v21 regression evidence](../SuperAI_v21/PlayMode_Verification.md) |
| 25 | 8/8 grounded native wires and official 5/5 with all three authored parts in their initial slots | [Workstation replay](../SuperAI_v23/v23.2/Level_025_Stock_PlayMode.txt) |
| 37 | 7/7 original-hand wires and official 6/6 with temporary Factory authorization | [Kelvin replay](../SuperAI_v23/Level_037_Factory_PlayMode.txt) |
| 48 | 13/13 original-hand wiring, native registration operation and official 6/6 | [Safe retraction replay](../SuperAI_v21/Level48_SafeRetraction.md) |
| 94 | 42 native original-hand connections and official 6/6 | [Board replay](../SuperAI_v21/Evidence/v214-board94-auto.txt) |
| 95 | 60 native original-hand connections and official 6/6 | [Board replay](../SuperAI_v21/Evidence/v214-board95-auto.txt) |
| 96 | W010 back blocked by the breadboard and tabletop approach constraints. The isolated board checkpoint digest matched. | [Latest v27 replay](../SuperAI_v27/Level96_PlayMode.txt) |
| 98 | W029 and W034 registered when grounded. W050 stopped at `Contacts` in that run. | [v27 W034 replay](../SuperAI_v27/Level98_W034_PlayMode.txt) |
| 99 | 83 native original-hand connections and official 6/6 under temporary authorization | [Board replay](../SuperAI_v21/Evidence/v214-board99-auto.txt) |
| 100 | Full native powered commissioning and official 6/6 under temporary authorization | [Commissioning replay](../SuperAI_v21/Evidence/v213-board100-commissioning.txt) |

See [Campaign Progress](Campaign_Progress.csv) for v28 attempt outcomes and links to the raw evidence. The project’s existing independent assessment restrictions remained in the runtime dispatch path.
