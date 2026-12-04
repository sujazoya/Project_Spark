# Performance audit

The existing Editor log contained 3,440 matching measurement bridge warnings before the change. The guarded Level 21 fixture forced eight new native solves, received eight verified measurement frames, and recorded zero repeating bridge warnings. Applicable missing bindings remain visible through `LastIssue` and a bounded console reminder. [Verification log](Evidence/Supervisor_PlayMode.txt)

The fixture captures individual command durations in milliseconds. These are Unity Editor observations from one workload. Android frame time, device allocations and touch throughput remain unverified.

One current Editor pass measured 15.72 ms for the 516-card availability scan including CSV row formatting and excluding file output. The managed heap changed by 57,344 bytes during the measured work. The Mono thread-allocation counter was unavailable. This is an Editor verification workload, and its heap delta is not a per-command allocation metric. [Functional timing trace](Evidence/Functional_PlayMode.txt)
