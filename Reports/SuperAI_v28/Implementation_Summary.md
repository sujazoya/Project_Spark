# Auto Draw v28 implementation

The Factory now imports the native workstation procedures for Levels 21 and 25 and the exact board procedures for Levels 96 and 97. It preserves recorded approvals and uses the existing Engineering Control Hub, Spark Live router, original-hand performer, player tools and official evaluator.

**Project Spark → SUPER AI → Auto Draw Factory → COMPLETE CAMPAIGN** scans all 130 registrations, reconciles drafts, runs the Editor safety self-test and queues the next compatible isolated fixture or wire-only campaign batch. Completed attempts persist in the evidence files. Running the command again resumes at the next pending batch. Coverage distinguishes retained observations, current attempts, reviews and authored-source blockers. Level 20 is excluded from Factory writes and from the v28 replay queue.

The Voltage Guardian procedure requests a checked walking and pickup approach for W001/01 and a checked original-hand withdrawal for W001/03. The board motion planner can retry up to three distinct grounded two-contact stances on routes whose native controller opts into pickup recovery. Each stance still uses the existing cable-span, NavMesh clearance, original-hand reach and collision checks. The workstation replay verifies the native stock already in its authored slots and requires placement events for empty slots. It also checks the campaign checkpoint.

## Changed implementation files

- `Assets/ProjectSpark/AutoDrawFactory/Editor/SparkAutoDrawCampaign.cs` and its Unity metadata
- `Assets/ProjectSpark/AutoDrawFactory/Editor/SparkAutoDrawCampaignVerification.cs`
- `Assets/ProjectSpark/AutoDrawFactory/Editor/SparkAutoDrawFactoryBuilder.cs`
- `Assets/ProjectSpark/AutoDrawFactory/Editor/SparkAutoDrawFactorySelfTest.cs`
- `Assets/ProjectSpark/AutoDrawFactory/Editor/SparkAutoDrawSourceDiscovery.cs`
- `Assets/ProjectSpark/AutoDrawFactory/Runtime/SparkAutoDrawRuntime.cs`
- `Assets/ProjectSpark/SparkV5/Pro/Integration/Editor/SparkWorkbenchVerification.cs`
- `Assets/ProjectSpark/SparkV5/Pro/Integration/Editor/SparkWorkstationVerification.cs`
- `Assets/ProjectSpark/SparkV5/Pro/Integration/SparkNativeWireCinematic.cs`
- `Assets/My_Assets/_Project_Spark/Prefabs/Levels/Level_97_Layout/Level97/SparkLevel97AutoProcedure.cs`

See [Campaign Progress](Campaign_Progress.csv), [Auto Draw Coverage](AutoDraw_Coverage.csv), [Play Mode Verification](PlayMode_Verification.md) and [Remaining Blockers](Remaining_Blockers.md).
