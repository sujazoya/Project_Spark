# UI Baker Omega V2 performance evidence

All samples are Unity Editor Play Mode on Windows at 1920 × 1080. Before is the pre-conversion harness run. Intermediate is the verified run with deferred Live, baked Campaign and monitor changes. Latest is run20261216214656 with deferred shop catalog, inventory pooling and asynchronous Campaign loading.

| MainMenu sample or event | Before | Intermediate | Latest |
|---|---:|---:|---:|
| Canvases | 61 | 59 | 59 |
| Active | 25 | 25 | 25 |
| Inactive | 36 | 34 | 34 |
| RectTransforms | 4651 | 3717 | 3537 |
| Graphics | 4319 | 3515 | 3335 |
| Buttons | 871 | 670 | 634 |
| Live instances | 1 | 0 | 0 |
| Loaded GameObjects | 6277 | 5343 | 5163 |
| Allocated MiB | 1512.50 | 1551.52 | 1531.91 |
| Reserved MiB | 3627.20 | 4559.20 | 4478.14 |
| Managed heap used MiB | 1362.22 | 1553.53 | 1582.77 |
| Sample frame ms | 14.70 | 16.03 | 15.96 |
| Scene activation wait s | 5.02 | 4.93 | 4.95 |
| Live first visible ms | 80.38 | 118.91 | 112.71 |

The latest menu had 1114 fewer RectTransforms (24.0%). These are loaded object counts including inactive objects, not creation-event totals. Nested canvas subtree counts overlap. Active canvas count did not fall. The Shop hierarchy went from 442 to 262 RectTransforms at the menu. Its catalog is created on the first request. The hidden Live instance count went from one to zero.

The test samples five seconds after scene activation. Timings include Editor scheduling. The first run opened Live under the hub overlay. Later tests resumed the lab. First visible means the controller was active. The timings do not isolate rendering or first input readiness. The latest test additionally scans for missing behaviours. Its Editor process was restarted between sessions. Session cache, focus and memory pressure differ. The 48.52 s early after.txt observation included a manual wait for Bootstrap readiness and was excluded from this comparison.

The latest activation wait is close to the baseline. Live first-open latency increased. A previous run at 21:39:42 measured 8.03 s for activation, 138.1 ms until Live visibility and 1,368.91 MiB allocated. Variation across runs prevents a repeatable memory claim. The intermediate result had higher allocated and reserved memory than the baseline. No Android memory or startup improvement is certified. Frame times are single-frame samples. Heap used is a gauge. Allocation rates, separate activation cost, full CPU frame traces and Canvas rebuild CPU cost are unavailable.

## Latest instrumented intervals

| Marker | Calls | Median ms | Maximum ms |
|---|---:|---:|---:|
| SparkUIOmega/SparkCampaignPanel/Build | 2 | 11.162 | 14.586 |
| SparkUIOmega/SparkCampaignPanel/Initialize | 1 | 17.076 | 17.076 |
| SparkUIOmega/SparkCampaignPanel/SelectChapter | 2 | 113.949 | 145.548 |
| SparkUIOmega/SparkNexusPanel/Build | 1 | 84.279 | 84.279 |
| SparkUIOmega/SparkNexusPanel/OnEnable | 1 | 0.224 | 0.224 |
| SparkUIOmega/SparkUIMonitorDashboard/Awake | 1 | 28.482 | 28.482 |
| SparkUIOmega/SparkUIMonitorDashboard/Build | 1 | 7.743 | 7.743 |
| SparkUIOmega/SparkUIMonitorDashboard/RebuildRows | 61 | 0.444 | 2.097 |
