# Application compatibility · 0.4.2

| Client | Verification and mechanism | Evidence and limits |
| --- | --- | --- |
| Microsoft Edge | System msedge.exe, Microsoft Corporation signer, WinVerifyTrust, separate InPrivate profile and SOCKS5 | Local owner and acknowledgement checked. Default loopback bypass detected by negative control. No all-tab claim. |
| Google Chrome | System chrome.exe, Google LLC signer, WinVerifyTrust, separate Incognito profile and SOCKS5 | Same scope. Separate temporary job tested alongside Edge. |
| Firefox | [Mozilla connection settings](https://support.mozilla.org/en-US/kb/connection-settings-firefox) document manual proxy configuration. | Research only. No verified launcher, profile changes, route or fallback observation. |
| curl | [Official proxy options](https://curl.se/docs/manpage.html#--socks5-hostname) support per-command SOCKS5. | Research only. No executable selection or command generation. |
| Discord desktop | No approved adapter. | Website and WSS checks do not verify desktop authentication, signaling, UDP or calls. |

Applications displays the resolved path, compatibility, launch status, proxy endpoint, latest test and last acknowledged successful test for the recognized network when retained. Old records without acknowledgement are not upgraded to verified results. The browser requests a local page. FlowDPI verifies local peer ownership and separately contacts the fixed Discord gateway over SOCKS5. Browser acknowledgement is a second local observation. No browser traffic is decrypted. See SMART_ROUTING.md and QA.md.
