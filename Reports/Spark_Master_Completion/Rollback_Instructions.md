# Rollback

Review the source diff for the files listed in [Changed files](Changed_Files.md). Reverse only their master-completion hunks and remove the new verification script and its own metadata if they are no longer wanted. Keep the existing `SparkV30561SupervisorVerification.cs`, MainMenu and monitor edits. The authored campaign, plans, robot prefab and player progress should not be restored from an older project snapshot for this rollback.

The [file hash comparison](Evidence/Protected_Files.txt) provides the protected baseline for inspecting any suspected unintended changes.
