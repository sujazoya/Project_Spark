# Shader property reference

ProceduralSurface: `_Tint` HDR color; `_Shape` 0 Ring, 1 Scan, 2 Burst, 3 Smoke-like mask, 4 Core, 5 Grid, 6 Field motif, 7 Beam; `_Strength` emission gain; `_Phase` normalized animation phase; `_Opacity` alpha. Set through service MPB. Billboard masks are additive and depth tested, not physical volumetrics.

WireFlow: `_Tint`, `_Strength` normalized display magnitude, `_Direction` +/-1, `_Speed` illustrative packet speed, `_Repeat` packets per normalized UV, `_Fault` explicit binary fault. This requires ordered UVs/path; speed is not electron speed.

Particle: `_MainTex` RGBA mask, `_Gain` brightness. CPU ParticleSystem supplies vertex color. Other original mask PNGs are available for custom authored materials but not automatically wired.

SparkGraphFunctions.hlsl: Shader Graph Custom Function node, File mode, Float precision. Functions SparkPulse (U, TimeValue, Speed, Direction, Repeats -> Pulse), SparkFresnel (Normal, View, Power -> Mask), SparkScan (UV, Phase, Width -> Mask), SparkGrid (UV, Density, Width -> Mask), SparkThermal (NormalizedVisualTemperature -> Color). Native editable graph assets are NOT included; manually create and connect nodes in installed Shader Graph after version validation.
