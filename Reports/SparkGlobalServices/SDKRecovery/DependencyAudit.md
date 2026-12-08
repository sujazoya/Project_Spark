# Android dependency audit

## Toolchain and project settings

- Unity 6000.3.19f1 Android module includes the API 36 `android.jar`, Android build-tools 36.0.0, OpenJDK 17.0.18, Gradle 9.1.0, and NDK 27.2.12479018.
- Project settings use `com.sarabix.spark`, version 0.1.0, bundle code 1, minimum API 25, target API 36, ARM64, and IL2CPP.
- Unity 6000.3.19f1's live **Player → Android → Publishing Settings** showed the custom Main Gradle, Gradle Properties, and Gradle Settings templates checked and displayed their project paths. The legacy YAML fields initially read `0`. Unity serialized all three as enabled after inspecting the pane. No checkbox changes were needed.

## SDK dependencies

| Source | Direct Android artifact |
| --- | --- |
| Play Games 2.3.0 | `com.google.android.gms:play-services-games-v2:22.1.0`, `com.google.android.gms:play-services-nearby:18.5.0` |
| Firebase Auth 14.2.0 | `com.google.firebase:firebase-auth:25.0.0`, `com.google.firebase:firebase-auth-unity:14.2.0` |
| Firebase App 14.2.0 | `com.google.firebase:firebase-common:23.0.0`, `com.google.firebase:firebase-app-unity:14.2.0`, `com.google.firebase:firebase-analytics:24.0.0`, `com.google.android.gms:play-services-base:18.11.1` |

The Google Maven POMs for Games v2, Nearby, and Firebase Auth returned HTTP 200. Firebase's two local Unity AAR inputs contain AArch64 libraries with 16 KiB ELF segment alignment, and the Play Games local support AAR contains Java 11 bytecode and no native ABI dependency. EDM 1.2.190 remains the single installed resolver. Firebase Auth and App DLL digests both match the supplied Firebase 14.2.0 distribution.

Unity ran **Assets → External Dependency Manager → Android Resolver → Force Resolve**. EDM recorded both Play Games coordinates along with the six existing Firebase and Google entries. It wrote the same list into `mainTemplate.gradle` and restored both Firebase Unity AARs and POMs in the generated Maven repository. A comparison with this Unity installation's stock templates showed only EDM-managed blocks. Those blocks contain the dependencies, local Firebase Maven path, Google Maven URL, AndroidX and Jetifier properties, and non-ARM64 packaging exclusions.

The Google Play Games Android support AAR is enabled for Android and disabled in the Editor. The parallel Firebase Auth DLL under the iOS directory is excluded from Android and Editor imports. Unity resolved the Editor Auth type from the cross-platform Firebase DLL.

An isolated dependency-only Gradle run used Unity's Gradle 9.1.0, Android Gradle Plugin 9.0.0, OpenJDK 17, and API 36 with the resolver's eight direct coordinates. It resolved 92 entries representing 88 unique Maven artifacts. The first generic Gradle probe lacked Android variant-selection rules. The corrected probe used the Android library plugin and succeeded without running a package task. [GradleResolution.txt](GradleResolution.txt)

The bytecode scan covered those 88 artifacts and the local Play Games support AAR. Across 13,857 distinct class names, it found zero names in multiple artifacts. The highest declared minimum device API was 24 and the highest declared minimum compile API was 34. These fit Spark's configuration of minimum API 25 and compile API 36.

## Evidence boundary

The tooling, repository checks and archive inspection establish resolution prerequisites. Gradle manifest merge, IL2CPP linking, signed package execution, and a live Firebase dependency check on Android require a separately authorized device verification phase.
