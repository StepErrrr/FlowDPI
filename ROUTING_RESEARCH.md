# Routing boundaries · Границы маршрутизации

В этой версии доступны прямые проверки и локальный SOCKS5. Клиент должен сам поддерживать SOCKS5 и использовать указанный порт. Настройки Windows и других программ не изменяются. DNS проверяется отдельно через Windows.

| Approach | Decision |
| --- | --- |
| Direct | Production web checks disable inherited HTTP proxy selection. The OS network path, VPN and DNS configuration still apply. |
| Explicit SOCKS5 | Scoped .NET HTTP and WebSocket requests use the loopback proxy without a bypass list. A client with its own SOCKS5 support can opt in separately. FlowDPI cannot attest to that client's route. |
| Application rules | Unavailable. Chromium documents [SOCKS5 over TCP and name resolution](https://chromium.googlesource.com/chromium/src/+/HEAD/net/docs/proxy.md). Embedded clients can use independent stacks. Confirm each client with a controlled endpoint and negative test after stopping the proxy. |
| Windows settings | Unavailable. [WinHTTP](https://learn.microsoft.com/en-us/windows/win32/winhttp/about-winhttp) and user Internet settings have distinct consumers. Neither guarantees universal routing. A future implementation needs opt-in, a per-user snapshot, conflict detection and crash-safe restoration. |
| UDP | [RFC 1928](https://www.rfc-editor.org/rfc/rfc1928) describes UDP ASSOCIATE. [Upstream](https://github.com/hufrea/byedpi/blob/v0.17.3/proxy.c) has UDP handling. This build disables it. A direct HTTP/3 test cannot verify Discord voice. |
| External redirectors | No dependency approved. Per-process interception or a virtual adapter can require services, signed drivers and privileged changes. Review licensing, DNS, IPv6, UDP, loop prevention, recovery and update provenance before considering one. |

[Discord voice](https://docs.discord.com/developers/topics/voice-connections) requires its own signaling and media path. Gateway Hello ends before authentication. The YouTube oEmbed call validates metadata for a public video. [Data API access](https://developers.google.com/youtube/v3/guides/authentication), media CDN segments, rendered frames and prolonged playback remain untested. No credentials, voice capture or private messages are needed for these probes.
