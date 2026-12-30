# FlowDPI 0.8.0 Preview
- dev/0.8.0-performance from 691c560. Separate StepErrrr/FlowDPI-080-Preview. Stable archives external to this tree.
- Window.cs, SmartEngine.cs, Core.cs, Setup.iss. Startup overlap, bounded network settling, cached SQLite writes. Build with build.ps1 -Integration -SmartArchive as in README.md.
- QA Release build clean. 24 targeted checks passed. Final regression log bin/qa-smart/results.txt, status in external QA report.
- Pending physical sleep, interface handover, live WinDivert and long soak. Installer definition requires independent build and validation.
