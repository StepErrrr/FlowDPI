# FlowDPI 0.5.1 Preview

## Один сеанс до 300 секунд

**Стоп до UAC.** Для зачёта нужен подтверждённый физический выход тестовых клиентов при сохранении туннеля Codex. При смешанном или неясном маршруте запуск отложить. Flowseal видит физический интерфейс и не меняет маршруты приложений. На текущем ПК Chrome виден только на Wintun. Счётчики всего Chrome не отделяют чужие вкладки. Не закрывать пользовательские приложения принудительно.

До сеанса проверить SHA-256, распаковать полную версию в новую локальную папку. В обычной PowerShell из исходников выполнить `./Observe-Trial.ps1` и сохранить путь JSONL. Проверить на том же клиенте без движка контрольное воспроизведение `node Validate-YouTube.cjs --live | Tee-Object control.txt`. Сверить локальные адреса соединений именно тестового клиента с интерфейсом. Для UDP требуется отдельное подтверждение физического маршрута. Не считать выход INCY через Ethernet доказательством маршрута приложения. Подготовить вход в Discord и свой разрешённый голосовой канал заранее.

Только после проверки маршрута и отдельного решения оператора запустить `./Observe-Trial.ps1 -Seconds 390` в обычном терминале. Он пишет только времена и счётчики в %TEMP%. Открыть FlowDPI.exe без повышения прав, не включать ByeDPI. Настройки → Flowseal → Выбрать ZIP → официальный zapret-discord-youtube-2.0.0.zip. После команды оператора нажать «Начать тест (UAC)» один раз. Подтвердить только системный Windows PowerShell, запускающий проверенный trial\Test-Flowseal.ps1. Сценарий проверит Defender, архив и драйвер, удалит только известный старый набор при полном совпадении, создаст временную папку в Program Files и запустит winws2 с WinDivert. Это может затронуть другие программы. Не подтверждать повторный запрос. При смене туннеля, потере Codex или ошибке сразу нажать «Остановить».

| Время | Проверка | PASS | Журнал |
|---|---|---|---|
| 0–20 с | Запуск | Один winws2 и одна служба WinDivert Running с путём текущего сеанса, без ciadpi, Codex остаётся в туннеле | JSONL и состояние интерфейса FlowDPI |
| 20–175 с | YouTube | В отдельном обычном терминале `node Validate-YouTube.cjs --live | Tee-Object video.txt`. decoded60s=true, есть живой медиапоток, время и показанные кадры растут 60 с без перемотки | video.txt |
| Параллельно | Discord Desktop и TCP | Клиент вошёл в аккаунт, установлен физический TCP, соединение стабильно. Сам оператор отправил и получил контрольное сообщение в разрешённой беседе | JSONL, «Проверить сокеты», ручная отметка без содержания |
| 60–180 с | Voice и UDP | Оператор и согласившийся собеседник слышат друг друга 60 с. Статистика клиента подтверждает приём и передачу UDP через проверенный интерфейс | До и во время звонка записать время, потери, входящие и исходящие счётчики без аудио |
| По возможности | QUIC и смена CDN | Успешный медиазапрос h3 для QUIC. Для динамического CDN успешные запросы к нескольким адресам за сеанс без перезапуска, подтверждённый маршрут | protocols и cdnAddresses в video.txt |
| До 240 с | Остановка | Нажать «Остановить». В течение 35 с winws2, WinDivert и временные папки отсутствуют, исходные интерфейсы и маршрут Codex сохранены. Discord закрывает оператор | JSONL до и после, сверить sc.exe query WinDivert и Program Files |
| После | Резервный режим | Только после чистого отката запуск ByeDPI даёт рабочий локальный SOCKS5, остановка освобождает порт | Интерфейс FlowDPI и JSONL |

Отметить каждую попытку с временем. FAIL при ошибке запуска, нарушении маршрута, обрыве, зависании, отсутствии ожидаемого результата в выполненном тесте или неполной очистке. При отсутствии разрешения, статистики, смены CDN или попытки HTTP/3 записать «не проверено». HTTP 200, UDP-сокет, открытое окно или один таймер не доказывают совместимость. Не продлевать сеанс ради QUIC, смены CDN или голоса. Локальные тесты --test и проверка --Preflight не измеряют живую сеть.

0.5.0 partial profile on Ethernet returned Discord API HTTP 200 twice. Gateway timed out, Desktop used mixed sockets, voice was untested and the YouTube watch page failed. One old staging directory remained after driver removal.

## FlowDPI 0.4.4 Preview

Windows x64, signed Chrome, fresh test profiles, pinned ByeDPI at the existing excluded path. INCY stayed connected. These tests cover physical split egress, not an installation with the VPN absent. The new ZIP was not added to INCY. No global setting changed.

The record-first run returned both owned callbacks and all four service signals at 1.2, 28.2 and 74.4 seconds (891, 825, 19918 ms). Earlier runs included timeouts. Samples cover public Discord API, gateway Hello, YouTube oEmbed and a decoded thumbnail. No continuous authenticated session was tested.

The ordinary watch page for M7lc1UVf-VE loaded with HTTP 200. No decoded frames or playback progress with record-first or record-sni. Chrome reported aborted, closed and failed SOCKS connections. Alternate record offsets, IPv4 and bounded retries did not establish playback. Some /videoplayback requests returned HTTP 403 while others timed out. The response alone does not identify who denied the request. A second public video also stayed at zero. With the same Chrome and record-sni, a separate MDN MP4 delivered 1,128,375 bytes and 150 frames in 5.055 seconds. This rules out a general inability to decode that control format. No signed media URLs, cookies or credentials are included.

Signed Discord Desktop 1.0.9275 in a temporary environment showed Starting. Three to four proxy connections and a separate outbound TCP 443 socket were observed. Its route was therefore mixed. Login, full desktop connectivity and voice were not confirmed. No microphone or private communications were inspected. Chromium SOCKS5 carries TCP only, and the engine disables UDP. See https://chromium.googlesource.com/chromium/src/+/HEAD/net/docs/proxy.md and https://docs.discord.com/developers/topics/voice-connections .

# FlowDPI 0.4.3 Preview

After the user reconnected INCY, default and engine egress IPs differed. Matching outbound connections over Ethernet were observed for Discord, gateway, YouTube and thumbnail hosts. Wintun alone cannot identify final egress. DNS independence and operation on a VPN-free host were not measured. The test runner used the existing excluded engine path, with the same pinned binary. Exclusions do not automatically follow a ZIP to a different directory.

Direct, Standard and Compact8 each returned 3/3 for Microsoft, 0/3 for Discord and 0/3 for YouTube. TCP succeeded but TLS timed out. In a separate Node diagnostic, Standard received only the 12 SOCKS bytes before timeout with TLS 1.2 and 1.3. Changing TLS record boundaries restored both requests on three full-size TLS 1.3 trials. A smaller TLS 1.3 hello still failed. Schannel continued to fail. This suggests sensitivity to ClientHello shape. The cause and filtering device are not established.

Chrome with Standard failed both service rounds. record-sni passed twice initially and once out of two in a repeat. record-first then passed both and persisted in a test SQLite store. Each pass required the owned loopback round trip, Discord gateway JSON and WebSocket Hello, YouTube oEmbed video metadata and decoded thumbnail. These trials used 20 s each. The release permits 27 s because successful trials took up to 19.93 s. No direct Chrome baseline was inferred from Windows VPN defaults. The M7lc1UVf-VE watch page loaded in an isolated muted Chrome session, but playback remained at 0:00. No account, voice channel, audio capture or UDP test. Older results below predate the routing change.

# FlowDPI 0.4.2 · Проверка сети

INCY 3.8.6 был активен. В интерфейсе есть «Прокси по приложениям». Исключения не применялись. IPv4 через Wintun, включая оба полумаршрута /1. Direct означает только отсутствие SOCKS5. Все ранние результаты ниже могли зависеть от VPN. Для независимого подтверждения нужен отдельный разрешённый выход с проверкой физического маршрута и DNS. Отсутствие известного адаптера само по себе этого не доказывает.

**Эффективность обхода DPI не установлена.** Предоставленная сеть не имела независимо подтверждённой фильтрации тестовых адресов. Контрольные адреса доступны через туннель без SOCKS5. Это ограничение эксперимента, которое нельзя устранить увеличением числа успешных запросов.

## Reproduction on an authorized network

1. Unpack a verified full ZIP. Keep the system proxy, DNS, access link and other traffic conditions stable. Use only a network where direct and proxy comparisons are permitted. The comparison explicitly sends direct web requests.
2. Select ByeDPI on Home. While monitoring is stopped choose Compare profiles. Keep the same network until completion. This launches only temporary engine instances, leaving the configured port free. No service, route or browser change is needed.
3. Review History and Networks. Export only if desired. Repeat independently and compare individual targets and failure stages. A network change or cancellation prevents committing a partial comparison. The diagnostics ZIP supports one direct round from the direct checks button.
4. For browser controls start SOCKS5, open Applications, enable the browser and click Test. Check both local owner observations and the relayed HTTP status. Ordinary pages and every other browser connection remain outside the test.
5. For a filtering study obtain independent confirmation from the authorized network operator or an independently controlled test environment identifying the affected destination, protocol, condition and time window. Preserve that evidence separately. Compare against an authorized unaffected control under matching conditions and repeat across distinct windows. Do not infer the cause from a reset, timeout or successful proxy request. FlowDPI does not ingest proof of filtering or automatically declare circumvention.

## Measurement protocol

See [balanced sampling](BENCHMARK_METHODOLOGY.md). Fixed GET targets are listed below.

| Target | URL |
| --- | --- |
| Control | https://www.microsoft.com/ |
| Discord | https://discord.com/api/v10/gateway |
| YouTube | https://www.youtube.com/ |

Windows resolves IPv4 locally before every request. The first IPv4 per target is held in memory for this comparison. If it disappears from a later answer that observation reports AddressChanged. No address is persisted. Each direct socket connects to that IP. Each SOCKS5 socket verifies loopback ownership against the live engine PID and uses a CONNECT request for that same address. A positive SOCKS reply is the proxy's report of TCP establishment. TLS verification uses the original hostname and OS certificate validation. Measure to HTTP headers, with no redirects, cookies or credentials. A 2xx is HTTP reachability only. Each request has an eight-second budget. The comparison budget is 110 seconds. Broader Discord WSS and YouTube metadata, image and media tests remain separate from this benchmark. Both profiles vary capacity and buffering only.

## 0.4.2 observation

All nine warm-ups and 27 measured requests returned success. The direct, standard and compact8 medians were 256, 288 and 230 ms. The two proxy paths verified all 18 measured socket owners. No independent filtering evidence or latency superiority established. See QA.md.

## Archived 0.4.1 observation · unequal sample counts

Both runs returned HTTP 200 on all controlled requests. The following medians pool targets and are descriptive only. Different server load, ordering, caching and paths can dominate the small differences.

| Path | Passed | Median to headers | Difference vs direct |
| --- | ---: | ---: | ---: |
| Direct | 18/18 | 280.5 ms | reference |
| standard | 12/12 | 277.5 ms | −3 ms |
| compact8 | 12/12 | 270 ms | −10.5 ms |

Comparison durations were 7954 and 7483 ms. No controlled timeouts. Both profiles scored AlreadyDirect twice. The default remained standard. Standalone runners linked production sources, with fresh in-memory profile history per run. Per-run evidence weight per target was 3/7 for direct and 2/6 for each proxy. These numbers measure support, not probabilities. The second run also checked the production browser relay in both browsers. See QA.md. No voice, actual playback, general application coverage, speed advantage or DPI effect established.
