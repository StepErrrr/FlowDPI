# FlowDPI 0.4.4 Preview

Browser checks distinguish API, gateway Hello, metadata and thumbnail results. They never substitute for native .NET TLS results. In the managed player, advancing media time plus a positive buffer for the sustained check takes priority on the next launch. Two consecutive 30-second buffering stalls lower priority. Player restrictions do not penalize the profile. A prior working profile must pass both service checks again before rollback. No in-session switch closes active browser tabs on a playback stall.

# FlowDPI 0.4.3 Preview

Browser selection is opt-in. The network and browser key scopes prior results. A stored winner is tried first and must pass twice in fresh profiles on every launch. Otherwise use Standard, then the remaining TLS record profiles. Two direct browser checks run only if no tunnel is detected. Under a tunnel, direct is unmeasured and successes remain unpaired. The unchanged Standard SOCKS5 path is a browser control. Maximum 27 seconds per browser check and 180 seconds overall. No Schannel ranking imports browser successes. Only paired native TLS timeouts with established TCP can contribute a gain under the existing repetition and control rules.

# Adaptive engine · Выбор профиля

The salted profile key includes detected, undetected or unknown tunnel context. Older keys remain visible but cannot seed the new ranking. Adapter detection is heuristic. Split routing under an unchanged adapter set may share a key. Inspect outbound labels before interpreting results.

До запуска прокси нажмите «Сравнить профили». Проверка отправляет публичные запросы Discord и YouTube. Во вкладке «Сети» видны результаты для этой сети. Во время стабильного соединения автоматических переключений нет.

## Candidates

Pinned upstream [v0.17.3 CLI](https://github.com/hufrea/byedpi/blob/v0.17.3/README.md) and its observed help define a closed set. Standard sets --max-conn 256 and --buf-size 16384. Compact8 uses 64 and 8192. Both require TCP-only loopback. Older compact observations retain a different key. These profiles tune capacity and buffering. No DPI technique is selected, and capacity under saturation is untested. No shell, free-form flags or commands from storage.

## Adaptive Core 2.1

The previous 43%, 33%, 33% were independent support values 3/7, 2/6 and 2/6 rounded separately. Their sum had no probabilistic meaning. Unequal route counts and percentage labels obscured that distinction. See BENCHMARK_METHODOLOGY.md for equal sampling.

| Component | Points | Value from 0 to 1 |
| --- | ---: | --- |
| Success | 40 | successful fraction |
| Stability | 15 | 1 minus transition fraction within run and destination |
| Median | 10 | 1000 / (1000 + ms) |
| P95 | 5 | same formula, neutral 0.5 below 20 successes |
| Timeout avoidance | 10 | 1 minus timeout fraction |
| Recovery avoidance | 10 | 1 minus recovery fraction in the last 24 plan observations |
| Resources | 10 | 1 minus mean cost |
| Total | 100 | weighted sum |

Cost averages CPU ms / 250 and peak sampled working set KiB / 32768, each capped at one. CPU deltas and working set are sampled around measured batches only. Zero CPU delta can reflect timer resolution. Missing costs and latency use 0.5. No matched data yields 50. For up to three retained benchmark sessions in the same scope let n count measured rounds. Support = n/(n+4). Score = 50 + support × (weighted sum − 50). Historical standalone tests have no comparative credit.

A gain requires working controls, stable destination selection, complete matched samples and all candidate requests passing. Direct TCP or TLS must fail at the same stage on the same target at least twice with no direct DNS, timeout, HTTP or other conflicting failure. Remote errors alone cannot demonstrate improvement. AlreadyDirect grants no gain. Preserve the eligible last successful active configuration or standard by default. To displace a viable choice require gains in two different sessions, support at least 0.60 and five points of advantage. A failed last plan can use a viable alternative. Revalidate after startup. No automatic changes while healthy.

## Recovery

One repair cycle per Start, with a cancellable 1.5 s cooldown, and a 65-second deadline. An unexpected process exit signals the monitor, closes the managed browser sessions and tries the same plan. A confirmed remote failure may instead try a different previously successful plan. Offline, DNS failure or a reported major outage suppress that change. A failed alternative permits one return to the same-network snapshot. Each restoration requires two new good observations and live listener ownership. Failure stops the session without a direct fallback. Repeated service failures stop after three failed monitor cycles at most. Healthy monitoring waits 90 s or for a network event. Neither browser reopens automatically. Recovery attempts record a process or proxy failure, confirmed service failure or rollback. Recovery history uses ↻.
