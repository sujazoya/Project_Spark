# Known defect resolution

| Defect | Current finding |
| --- | --- |
| Intermittent selection loss | The existing desktop Input System route already performs a UI raycast at press time. Typed Live commands in the new Play Mode fixture retained selection. An explicit clear invalidated the plan and no stale target was restored. The original intermittent pointer sequence has not been reproduced here. |
| Electrical evidence synchronization | The isolated fixture deliberately made evaluator revision stale against a clean native solve. The planner advanced only after official `EvaluateNow` matched the solver revision. One refresh per solve revision is permitted within that plan. |
| Measurement warning flood | Inactive or deliberately ignored bindings are evaluated at solve time and excluded from applicable failures. Missing applicable mappings remain diagnostic, with repeated identical warnings rate-limited per active layout. |
| Level 21 diagnostic plan | The existing authored recipe has an unapproved Factory draft with no reviewed revision. PHOENIX read current official evidence and accurately reported the missing review. The production plan was left untouched. |
| Director and NEXUS registry mismatch | The eight already-implemented PRIME and GENERATOR native routes now appear in the published director command list. |

The viewport regression reproduced a concrete selection clear from an on-display press outside the selection camera's viewport. `SparkSelectionController` now rejects that ray through the same helper used by gameplay input. The Unity regression verified that a valid empty-world press still clears selection and an invalid press preserves it. The originally reported intermittent pointer sequence has no matching trace yet. [Reproduction](Evidence/Functional_Before_Repair.txt) · [Current verification](Evidence/Functional_PlayMode.txt)

The ownership regression staged a native device review and reproduced a competing supervisor inspection. The Unified Supervisor and direct workflow now honor that pending review. The fixture routes a natural-language inspection through Spark Live, observes the blocker, and then confirms that the device owner's cancel releases it without acting on the supply. [Current verification](Evidence/Functional_PlayMode.txt)

The verification runner now records and compares the MainMenu file digest and logs any Editor `sceneSaving` event for that file while a master fixture runs. The first instrumented runs kept the same serialized bytes. The old before-and-after hash mismatch has no identified writer. [Before-fix trace](Evidence/Functional_Before_Repair.txt) · [Level 21 review evidence](Evidence/Level_021_Review_Readiness.md)

The NEXUS Continue card previously rejected idle construction because it was always classified as Resume. The current card distinguishes the two native intents and binds confirmation to the reviewed plan or existing operation revision. The pending approval remains specific to that intent when the live state changes. [Reproduction](Evidence/Continuation_Before_Repair.txt) · [Start and resume replay](Evidence/Nexus_Continue_PlayMode.txt)
