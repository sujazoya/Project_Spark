# Source investigation
15 C# files, zero missing per ExportReport.txt. Findings derive from the exported snapshot, not a full project/asset scan.

- LevelGamePlayManager.cs: LevelCompleted is Action<SparkLevelDefinition>. Private evaluator path invokes CompleteCurrentLevel(evaluation) if evaluation.IsCompleted; public CompleteCurrentLevel() invokes the same function with default evaluation. Do not interpret the event as competitive proof. HasCurrentElectricalEvaluation compares active level, binding, topology and solver revision; useful future evidence but not server proof.
- SparkLevelProgression.cs: LevelCompleted event from manager calls MarkCompleted(GetLevelIndex(level)). MarkCompleted is public. Save() serializes version 1 progress array in PlayerPrefs under configurable saveKey (default ProjectSpark.LevelProgress). ProgressChanged follows SaveIfEnabled() and Load(); ProgressReset follows ResetProgress(). Projection observes events and reads IsCompleted only.
- LevelGamePlayManager.cs: GetCampaignLevelIndices uses campaign chapter references, with independent serialized native slots. GetLevelIndex uses Array.IndexOf. IsCampaignLevel checks canonical membership when campaign exists. Audit explicit unique stable IDs and slots; no implicit index+1 mapping. Asset contents are absent from export.
- SparkBoardCheckpointStore.cs: internal static key-based PlayerPrefs access; Editor SessionState fixtures isolate test checkpoints. Not a safe generic cloud export API; key definitions and board payload schema need further source inspection.
- SparkAIStudentProgressCenter.cs: existing UI derives progress from evaluator/training keys; not a verified account backend.
- SparkAITeachingSessionSaveResume.cs: bounded study notebook with last question and answer, notes, history and backups. Exclude from automatic upload.
- SparkIdentityManager.cs: local guest ID and separate cloud UID, change event, explicit sign-in/link/sign-out. Do not associate existing device progress with UID without reviewed account migration.
- SparkGlobalServicesManager.cs: V1 lifecycle remains Editor-only sandbox. No competing live lifecycle created by V3.1.
- SparkUniverseCore.cs: V3 isolated owner/revision/checksum and catalog; motherboard candidate unlocks on level 120 in sandbox. V3.1 expressly excludes it until certification evidence exists.
- SparkUniverseProviders.cs: guarded staging sandbox Firestore transaction, browse-only Play Games. No native sync connected.
