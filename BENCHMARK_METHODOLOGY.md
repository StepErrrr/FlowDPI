# FlowDPI 0.8.0 · запуск и простой

Измеряйте от создания процесса до появления ненулевого MainWindowHandle окна приложения. Отдельно проверяйте WaitForInputIdle, штатное закрытие и код выхода. Для тёплого запуска сравнивайте медиану трёх повторов на одной машине. Первый запуск новой копии зависит от кэша и антивируса. Для холодного запуска нужны отдельные перезагрузки, без очистки системного кэша или отключения защиты.

После трёх секунд стабилизации записывайте CPU процесса, рабочий набор, частную память и число дескрипторов каждые 10 секунд. Фиксируйте отдельно работу без движка и с реальным трафиком. Для проверки утечек необходима длительная серия наблюдений и циклов открытия окон.

## 0.4.2 · Сравнение маршрутов

Остановите мониторинг. В настройках выберите Discord, YouTube или оба сервиса. Контроль Microsoft обязателен. На главной выберите ByeDPI → «Сравнить профили». Будут отправлены прямые запросы. Итоги доступны в «Истории». Используйте только сети, где сравнение разрешено.

| Block | First | Second | Third |
| --- | --- | --- | --- |
| 0 · warm-up | Direct | Standard | Compact8 |
| 1 | Direct | Standard | Compact8 |
| 2 | Standard | Compact8 | Direct |
| 3 | Compact8 | Direct | Standard |

One GET per selected URL per cell. Each route occupies each measured position once. Three measured requests per destination and route, nine per route by default or six for a single service plus control. Warm-ups are retained with zero support and excluded from all metrics. No retry or substitution of a failed sample. Fixed order balances positions, not all carry-over effects. Separate pinned processes use different ephemeral loopback ports. No driver or global changes.

- Identical URLs, headers, fresh HTTP clients, eight-second request deadline, local IPv4 selection, TLS verification and 2xx header validation. No redirects, cookies or credentials. See REAL_NETWORK_VALIDATION.md. No response body or playback claim.
- At most three simultaneous destination requests. One active route per block position. Total cooperative deadline 110 s plus cleanup. Abort on cancellation or detected network change. Startup failure is recorded separately, never counted as a request.
- Metrics include every measured attempt for success, timeout and consecutive within-target state changes. Latency uses successful DNS-to-headers durations, ordinary median and nearest-rank P95 only after 20 successes. The per-session UI consequently shows a dash for P95. The ranker can pool three sessions of the same scope.
- The displayed 95% Wilson interval estimates the successful fraction under a binomial model. Different sites, shared paths and serial dependence limit that interpretation. Treat it as descriptive. It is not a significance test or an interval for latency differences.
- Access uses success proportion. Reliability uses success proportion times the fraction of unchanged consecutive outcomes. Lowest median requires three successes per route. Equal values are ties. These summaries cannot authorize switching or establish DPI interference. Improvement rules and normalized weights are in ADAPTIVE_ENGINE.md.

Only the signed-off fixed destination sets are configurable. No arbitrary URL, port or request arguments. Historic 0.4.1 comparisons remain readable outside the new benchmark population.
