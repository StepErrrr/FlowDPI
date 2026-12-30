# Implementation comparison

Source inspection only. No competitor binary was executed. No performance ranking is implied.

- [Flowseal service.bat](https://github.com/Flowseal/zapret-discord-youtube/blob/main/service.bat) enumerates strategy scripts, parses arguments, creates an auto-start winws2 service, checks status and updates, and includes a diagnostic branch that can enable TCP timestamps globally. A resident service supports startup before opening an app. FlowDPI instead uses an opt-in UI startup entry, fixed arguments and a session-scoped child. This reduces persistent changes but requires a logged-in user and may require multiple UAC prompts.
- [Upstream service_create.cmd](https://github.com/bol-van/zapret-win-bundle/blob/12ca9245f2bac518ad412268e1387698f12e89d5/zapret-winws/service_create.cmd) constructs a persistent service with configurable filters. [blockcheck.cmd](https://github.com/bol-van/zapret-win-bundle/blob/12ca9245f2bac518ad412268e1387698f12e89d5/blockcheck/blockcheck.cmd) delegates to an elevated Bash test flow. FlowDPI exposes localized service results, reuses local profile observations and bounds recovery attempts. Its two TCP-only strategies have narrower coverage. External provisioning remains a setup disadvantage.

The inspected entry points did not establish service-specific voice success or cross-network learning. This does not establish their absence elsewhere. Compare recovery time, memory and CPU under identical faults and traffic before making comparative claims.

References for adapter semantics and licensing include [Zapret documentation](https://github.com/bol-van/zapret/blob/v72.13/docs/readme.en.md), [WinDivert](https://reqrypt.org/windivert-doc.html), and [Discord Gateway](https://docs.discord.com/developers/events/gateway).
