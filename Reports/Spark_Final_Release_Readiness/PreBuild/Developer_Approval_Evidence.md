# Smart Build developer review

Open **Project Spark → Smart Build → Build Command Center** and use **Readiness Gates** with Android selected. Each button records a separate approval against the current project fingerprint. Saving source or asset changes after review can make those approvals stale.

| Review button | Evidence to review |
| --- | --- |
| **Approve abilities** | The accepted V3.1 ledger retains scoped evidence for 468 commands and 81 passing Smart batches. The other 48 commands have no fresh per-command assertion in that pass. Existing native Level 1 gameplay and current pointer evidence are available separately. |
| **Approve finalization** | Review the first gate, the restored MainMenu sprites, TV Play Mode results, Android configuration, signing status and the latest Smart Build findings. The separate test receipt and any physical Android checks retain their own status. |

[Accepted V3.1 evidence](../../Spark_Master_Certification/Continuation_V3_1/Readme.md) · [516-command ledger](../../Spark_Master_Certification/Continuation_V3_1/Command_Verification_516.csv) · [Native Level 1 evidence](../../Spark_Master_Certification/Continuation_V2.md) · [Spark Live pointer results](../Evidence/Practical_SparkLive_Pointer_After.txt) · [MainMenu Edit Mode](MainMenu_EditMode.xml) · [TV Play Mode](TV_PlayMode_Retry.xml)

Enter this packet’s path as the review evidence reference. Record **Approve abilities** first and **Approve finalization** after reviewing both the integration results and open findings. Record each approval only if you accept the evidence for the current revision.

Smart Build fingerprint **660cc1a3cbd202f1d5a0ad943e09c91363df8f918f40eea7e548cb376238e329**. [Current development preflight](../../../Builds/SparkSmartBuild/Reports/20261212_185539_910_a04bb6a3.json)
