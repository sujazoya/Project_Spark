# Related Unity diagnostics

- The Level 103 and 104 generator commands now have distinct art-layout menu paths. The existing gameplay builders and earlier remapped Level 96 and 97 workshop tools keep their paths.
- Cinemachine 3.1.7 includes an Editor sample assembly reference to `Unity.RenderPipelines.HighDefinition.Editor` and two package files named `CinemachineVirtualCameraBaseEditor.cs`. This project uses URP 17.3.0. Unity compiled with those package warnings. Package and render settings were left intact.
- Entities 1.4.7 includes an internal assembly reference to GUID `807be9350277eff4182cd3600de41d3a`. The installed project still reports that reference as unresolved. Entities IL postprocessing completed during the current compilation. The package remains installed.
- D3D12 reported a 28,855,008-byte upload against a 16,777,216-byte buffer. The Editor also logged a separate 268,435,456-byte request. The 28.86 MB warning came between loading Bootstrap and integrating MainMenu in the original audit. The messages do not name the resource or establish a driver fault.
- The original licensing log reported an unavailable access token and successful entitlement resolution. The current Editor compiled and ran Play Mode. Credentials were untouched.
