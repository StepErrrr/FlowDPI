# Smart routing 0.4.2 · Маршрутизация

FlowDPI.exe and engine/ciadpi.exe are the only production executables needed for Compare. A standalone test runner uses probes.exe instead of FlowDPI.exe. Browser tests also need a dedicated executable path if testing outside a per-application VPN. A temporary profile alone shares the browser executable. Do not exclude a shared browser, Codex or ChatGPT. No VPN rules were applied.

На главной выберите ByeDPI, нажмите кнопку питания и перейдите в «Приложения». Включите Edge или Chrome, выберите «Проверить» для короткого теста или «Открыть» для работы. Подтвердите запуск отдельного окна. Контрольная страница появляется только при подтверждённом запросе через прокси. Сохраните работу перед остановкой. Перезапуск прокси, смена сети и завершение FlowDPI закрывают это окно со всеми вкладками. Обычные окна Edge не настраиваются.

## Scope

| Client | Route and evidence |
| --- | --- |
| FlowDPI | Explicit SOCKS5 for scoped web and WSS checks. Windows DNS measurements stay separate. Manual direct diagnostics bypass the app proxy. |
| Microsoft Edge | A separate InPrivate session with unique temporary user data. Requires the installed system Edge executable in Program Files or Program Files (x86), Authenticode validation, successful job assignment and a live proxy. No download. |
| Google Chrome | Separate Incognito session, verified Google LLC system installation, same loopback proof and process containment. |
| Other clients | Copy the SOCKS5 URI if the client documents support. Restore its previous setting yourself when done. FlowDPI cannot attest to these clients. |
| Discord desktop | No supported integration here. Authentication, voice signaling, UDP and calls unverified. |
| System | No global proxy, driver, PAC file, registry routing rules or interception. |

[Microsoft proxy options](https://learn.microsoft.com/en-us/deployedge/edge-learnmore-cmdline-options-proxy-settings) allow a per-process proxy. [Chromium proxy documentation](https://chromium.googlesource.com/chromium/src/+/HEAD/net/docs/proxy.md) describes implicit local bypass and TCP limitations. The dedicated window uses a fixed local SOCKS5 URI with no direct fallback list, disables QUIC and removes implicit loopback exceptions for this session. This changes how other local URLs behave in that window. Do not rely on it for isolation or anonymity. Browser policies, extensions, DNS, built-in services and other protocols can have different routing.

## Application controls

Discovery checks fixed system locations under Program Files (x86) and Program Files in that order. One installation per browser family is supported. Add accepts only the recognized signed executable. User-profile installs, arbitrary executables, shortcuts, Discord desktop and custom arguments are unsupported. Edge starts enabled for compatibility. Chrome requires opt-in. The profile controls permission to launch, never automatic launch. Remove hides the profile until added again. Close a running session before disabling or removing it.

Test connection launches a real headless browser. It records launch, an explicit SOCKS5 configuration, greeting, TCP ownership of the local request, a fixed relayed HTTPS response and a second owner check on the browser acknowledgement. The dedicated page gets only the status of the Discord gateway request that FlowDPI sends through the same engine. The timing includes acknowledgement. This does not independently verify direct navigation to Discord by the browser. The browser job then closes. Open creates the interactive session after confirmation. The active proxy appears only during a live session. Local ownership and acknowledgement state stay in memory. The relayed remote request is recorded locally when the network is known. No traffic interception, process injection or permanent proxy changes. Only the test builds can select the intentional direct negative control.

## What was observed

FlowDPI listens only on 127.0.0.1 at an ephemeral port. It passes a new random path to the dedicated browser. It matches the TCP peer tuple of that request against the Windows IPv4 connection table and the pinned child PID. An unexpected owner indicates a path around the managed proxy. Missing evidence, policy conflicts or a 20 s startup timeout leave the route unverified. Only a matching request receives the page. A different local process could initiate requests, so this is a functional path check, not client authentication. The test with normal Edge and Chrome loopback exemptions demonstrated direct detection. No traffic from other applications is captured.

## Optional playback

Click Test YouTube playback on the control page, then Play. The [official player API](https://developers.google.com/youtube/iframe_api_reference) loads on request. The test uses [Blender's public video](https://www.youtube.com/watch?v=aqz-KE-bpKQ). The page reports a positive loaded fraction during playback, two consecutive advancing time samples and 15 consecutive advances at one-second intervals separately. A pause resets the interval. These are player events, not a byte count or proof of the route of every segment. A HEAD response from redirector.googlevideo.com only establishes contact with the redirector. The independent [MDN sample](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Elements/object) requests bytes 0 through 32767, checks the video/mp4 type, exact read and ftyp marker and does not retain the content. Neither a header response nor this sample proves YouTube playback. No signed media URLs, private traffic, credentials or audio are collected. A player error or missing callback leaves playback unverified.
