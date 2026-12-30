# FlowDPI 0.5.2 Preview
- NativeKit + YouTubeAlt12. KitWorker.cs uses only the official ALT12 Youtube rule. General and ALT2 remain separate. ByeDPI fallback retained.
- KitConsole.cs and YouTubeTrace.cs track driver readiness, session, TCP/TLS/HTTPS, HTTP/3 and Discord API/Gateway. Validate-YouTube.cjs checks playback separately.
- Release QA build clean. 194 PASS including 46 integration in ../../work/qa052/results.txt. Profile isolation, local lifecycle/TLS and playback fixtures passed.
- ../FlowTest-052-ALT12/START.cmd. Wi-Fi 20261230-043810-bd6fda.jsonl: YouTube TLS/HTTPS 0/8 direct, 8/8 ALT12. Discord API and Gateway passed. Exit 0, driver/stage gone, network fingerprint unchanged, Defender on. User reports working. HTTP/3 failed both phases. 60 s video, voice UDP and external route unverified.
