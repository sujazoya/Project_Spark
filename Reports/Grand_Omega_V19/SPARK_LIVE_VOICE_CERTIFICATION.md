# Spark Live and voice

The missing local speech runtime was restored in the location already used by the Windows Editor provider. The host install is at `D:/Project_Spark_Master_Project/AI/SpeechServer`. The configured local Vosk Python environment, extracted small English model, and relocatable Windows sidecar use the existing repository launch and packaging scripts. No Windows binaries were added to Unity Assets.

- Unity's existing health monitor reached **Speech server ready**.
- The local Vosk server decoded the upstream reference WAV and a sentence synthesized by the existing Piper runtime.
- The packaged Windows sidecar decoded “hello spark please show me the voltage across the resistor” with confidence 1.00 and the fixture shut down its own process.
- Android retains the native on-device recognizer or configured HTTPS provider. Device permission and physical microphone, speaker and live wake-word behavior remain unverified.

Physical audio input was excluded from the fixture. A clean Unity session reported FMOD emulated output on this host. Piper synthesis is verified by the generated WAV and transcription. Physical speaker output and animation sync during audible playback remain open.

[Unity health](Evidence/Unity_PlayMode.txt) · [Recorded audio tests](Evidence/Vosk_Piper_Transcription.txt) · [Windows sidecar](Evidence/Vosk_Windows_Package.txt) · [Official Vosk model catalogue](https://alphacephei.com/vosk/models)

