# Local evidence and export · Schema 2

В разделе «История» при остановленном мониторинге нажмите «Экспорт без идентификаторов». Сначала требуется согласие, затем выбор нового файла. Проверьте содержимое перед передачей. Программа не отправляет отчёт в сеть.

## Local records

Memory.Readings is part of the existing Windows SQLite snapshot. Up to 210 readings are kept, dropping whole oldest runs. Observation history is separately bounded to 400 rows. A benchmark adds 36 readings by default or 24 for one selected service plus control. Origin Benchmark uses round 0 for excluded warm-ups and rounds 1–3 for measurement. Older Comparison records retain their original semantics. Manual direct diagnostics add three and an explicit browser relay test adds one remote reading if the network is still recognized. Repeated health monitoring remains in aggregate observations. Browser-local control results remain in memory. An aborted comparison does not count as a completed run.

| Field | Meaning |
| --- | --- |
| At, Network, Run | UTC start, local salted profile digest, random run GUID. Removed on export. |
| Source, Round | Benchmark, legacy Comparison, Diagnostic, Edge or Chrome and zero-based sequence. |
| Destination | Control, Discord or YouTube. See REAL_NETWORK_VALIDATION.md for the fixed URL map. |
| Mode, Engine, Profile | Direct with baseline and no engine, or SOCKS5 with byedpi-0.17.3 and standard or compact8. |
| Dns, Tcp, Tls | DNS returned an address, destination TCP established, TLS negotiated. Null denotes an unobserved stage. |
| RouteVerified | Null for direct, true for an owned SOCKS socket with successful CONNECT. False if unverified or lost. |
| Http, Ok | HTTP status or null. Success requires verified stages and HTTP 2xx. Content semantics are separate. |
| Error, Timeout | None, Dns, AddressChanged, Tcp, Proxy, Tls, Http, Redirect, Auth, Denied, RateLimit, Server or RouteLost. Timeout is independent of stage. |
| Ms | Elapsed milliseconds from DNS start to response headers or failure, including local SOCKS negotiation. |
| Confidence | max(successes, failures)/(n+4) within run, target and profile. Measures repeatability, including consistent failures. Warm-up support is zero. A single browser or manual result has support 0.20. Per-request support and normalized scoring weights are distinct. Acknowledged indicates receipt of the browser status callback with two verified local requests when recorded. |

Export is UTF-8 JSON with Schema 2, DpiVerified fixed to false and Runs. Each Run gets a fresh sequential number in the file. Tests retains the above operational fields without local IDs, timestamps, account information, cookies, IPs, executable paths, browser profiles, URLs or content. Timing and software details can still be distinctive. Export is local create-new only. User-selected synced folders may be synchronized by other software. Deleting a profile removes its local observations and readings, not previously saved reports.
