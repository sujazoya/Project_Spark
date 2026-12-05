# Android device acceptance

The Editor target is Android, configured for ARM64 and IL2CPP with a minimum API level of 25. The installed Unity Android modules include the SDK, NDK, OpenJDK and ADB. The ADB device list was empty during this verification.

Unity's managed Android script compilation passed and wrote a fresh Assembly-CSharp DLL. [Compile evidence](Android_Managed_Compile.txt)

The Android pointer uses the Input System touchscreen and the existing gameplay ownership checks. The Android voice path requests microphone permission and checks for an on-device recognizer. That provider requires API 31 and an installed recognition service. The Android manifest postprocessor declares microphone access and speech service visibility. Android TTS depends on the device engine and its installed voices. Editor speech evidence covers the Editor voice path.

## Device checklist for the later build phase

1. Install and launch on the minimum supported Android version and on an API 31+ ARM64 device with on-device speech. Verify aspect ratios, display cutouts and both wall camera buttons.
2. Drag stock from shelf to workstation. Use touch to start, extend, finish, undo and cancel a native wire. Verify UI touches never start world actions and a second finger or background transition releases the pointer.
3. Start with microphone access denied. Check the denial state and text fallback. Grant access, speak a known command, confirm the response uses the current loaded level, then revoke access and repeat. Check unavailable offline speech and missing language data in airplane mode.
4. Verify narration through speaker and Bluetooth. Interrupt audio, background and resume the app, and check that stale speech requests and native tool ownership clear.
5. Replay one approved native action and cancel while carrying a part. Verify collision-aware recovery, official evaluation, and checkpoint restoration after a cold restart and after forced termination.
6. Measure main-thread time, managed allocations, resident memory, garbage collection, audio underruns and thermals after warm-up and across repeated representative level changes. Repeat with voice enabled and disabled.

Generated manifest, IL2CPP conversion, touch hardware, microphone capture, device voices, audio routing and sustained device performance require the later build and device phase.
