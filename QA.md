# FlowDPI 0.8.0 Preview

В сборке NativeKit с FlowTests отдельно запускаются `FlowDPI.exe --test --stability` и `FlowDPI.exe --test --smart`. Для второго режима задайте FLOWDPI_TEST_ZIP как абсолютный путь к официальному архиву. Набор stability проверяет отмену, объединение уведомлений и сохранение SQLite. Эти проверки не заменяют реальный сон компьютера.

До 1.0 проверьте на отдельном ПК минимум один длительный сеанс с Wi-Fi и Ethernet, реальные сон и пробуждение, перезапуск, разрыв связи, доступ к сервисам и остановку драйвера. Сравните состояние сети и список драйверов до и после. При повторном запросе UAC без явного запуска остановите тест. Для проверки установки используйте обе локализации и сохранённую 0.7.0.

## Ранее · 0.4.4

46 focused checks passed. Added opt-in launch persistence, disabled browser handling, partial browser reports, playback scoping and rollback tests. See REAL_NETWORK_VALIDATION.md for live results.

# FlowDPI 0.4.3 Preview

See REAL_NETWORK_VALIDATION.md for public tests outside the VPN. The local suite exercises TLS timeout eligibility, browser-only ranking, fallback after partial success, separate browser histories and cleanup. Automated selection tests use an isolated fake. Live browser observations are separate.

# FlowDPI 0.4.2 Preview

Final production-source comparison with Wintun active took 4431 ms. All 27 scored sockets matched the tunnel after TLS, including 18 engine-owned outbound connections. Direct, Standard and Compact8 each passed 9/9 with medians 256, 288 and 230 ms, zero timeouts and no state changes. Standard retained. No P95 or VPN-independent result. Earlier measurements below may also include VPN traffic.

Windows x64, SDK 10.0.405. Run ./build.ps1 -Integration -Both for a single regression pass and two portable ZIPs. See bin/qa-portable/results.txt after building for individual checks and process timings. --smoke with an empty directory exercises both languages, actual browser controls, tray recovery and closing during monitoring. No interactive browsing claim.

The production-source runner measured all three GET targets in 5431 ms including nine warm-ups. Each route scored 9/9 with zero timeouts and zero state changes. Wilson 95% descriptive interval 70.08–100%. Medians were direct 284 ms, standard 272 ms and compact8 235 ms. P95 withheld. Standard scored 69.08 and compact8 69.18. Support was 0.43 for each. Both were AlreadyDirect, so standard was retained. No route advantage established by this sample. See BENCHMARK_METHODOLOGY.md.

Lifecycle checks exercise startup rejection, port collision, cancellation, child death, greeting deadline against a deliberately unresponsive local TCP peer, stale port reuse, recovery, rollback and cleanup. The stalled listener tests a hang symptom. No native engine deadlock is claimed. Browser controls and service diagnostics remain separate. Discord gateway and YouTube homepage were reachable. Prior Discord WebSocket, thumbnail, oEmbed and separate MP4 observations are archived below. No new authenticated, voice, UDP, DRM or playback test. Embedded playback remains unverified after error 150.

## Archived FlowDPI 0.4.1 Preview

## Проверки выпуска

На этой машине полная сборка прошла 93 автономные проверки и 43 интеграционные. Сборка без движка запускает 93 и 11. Проверены классификация ошибок, повторяемость измерений, вес наблюдений, удаление и чтение записей SQLite, исключение идентификаторов из JSON, смена профиля и подтверждение отката. На локальном TLS-стенде проверены 21 запись, 12 соединений через прокси и ответ HTTP 503 после успешного TLS. Тесты с имитацией не подтверждают обход DPI.

Run ./build.ps1 -Integration and ./build.ps1 -Integration -DiagnosticOnly in fresh output directories. Browser tests require both installed signed browsers for full coverage. The WPF --smoke test renders eight pages in two languages, exercises tray recovery and both test buttons, then exits during monitoring. --bench includes the local lab. Direct HTTP/3 was inconclusive.

## Production-source public tests

Two comparisons returned HTTP 200 on 42 of 42 staged requests, 18 direct and 24 via SOCKS5. The public browser control run returned two owned requests, an acknowledgement and proxied HTTP 200 from the remote Discord gateway per browser. Total elapsed time was 1334 ms for Edge and 908 ms for Chrome. The negative control separately detected direct local requests. See [protocol, medians and limits](REAL_NETWORK_VALIDATION.md). Both broad samples per plan also passed for Discord web, gateway discovery, Hello, YouTube site, oEmbed and JPEG. The independent MDN sample passed both paths. The Google Video redirector root returned 404. No new playback test was attempted. Previous error 150 remains unresolved. No authentication, voice, UDP or system routing claim.

## Timing sample

Windows x64, 12 logical CPUs. CPU is normalized by logical processors. WPF lab idle over 20 s showed no measurable increment and 143.6 MiB working set. Direct monitoring over 10 s used 1.263% and 165.7 MiB. Direct diagnostics took 262 ms. Separate child idle 6.66 MiB and no measurable CPU increment over 1.82 s. During 150 local groups the child used 2.30%. In this run startup took 106 ms, greeting 0.95 ms, comparison 394 ms, crash recovery 1634 ms, rollback 1755 ms and shutdown 1.78 ms. Test builds use local services. Public comparison required 7.48–7.95 s. Durations are observations on this host only.

## Archived FlowDPI 0.4.0 Preview

## Проверки выпуска

На этой машине полная сборка прошла 84 автономные и 38 интеграционных проверок. Диагностическая сборка запускает 84 и 11. Проверены сохранение настроек приложений, распознавание несовместимых EXE, раздельные профили сетей, отсутствие бонуса при прямой доступности, порог переключения, сбои и откат. Восемь экранов на двух языках, обе темы, проверка маршрутов из интерфейса, перезапуск после сбоя и закрытие из трея прошли проверку.

## Browser controls

Windows x64, SDK 10.0.405. Run ./build.ps1 -Integration and ./build.ps1 -Integration -DiagnosticOnly. Browser checks require the respective installed system applications and are skipped if absent. For UI checks run bin/qa-portable/FlowDPI.exe --smoke with a fresh output directory. New test profiles use separate browser jobs. The app logic uses the same fixed executable, trust checks and proxy arguments as the live launcher. Automated browser tests use headless mode. Normal interactive browsing and an additional Windows 10 host were not tested.

| Installed browser | Direct negative control | Via managed proxy | Launch to local request |
| --- | --- | --- | --- |
| Edge 159.0.4402.78 | Detected | PID matched | 320 ms |
| Chrome 159.0.8154.108 | Detected | PID matched | 219 ms |

The direct negative control retains the usual browser bypass for localhost. Both simultaneous proxy requests were confirmed, then both jobs were closed with the engine still healthy. This only proves the measured requests. The lab tested greeting, scoped HTTPS and WSS, media parser, failure after stopping, port release, controlled 503 rollback, cooldown, restart budget and child termination. The local MP4 parser fixture is synthetic. No real media conclusion is based on it.

## External tests

A separate runner linked the production sources and used public endpoints without credentials. Services already passed directly. Two bracketed profiles passed in 4966 ms. Standard 248 ms and compact8 244 ms were both classified AlreadyDirect. Standard remained selected. The direct baseline was 229 ms, final proxy sample 272 ms. These independent snapshots show no verified improvement or bypass. The child released its endpoint.

- Discord homepage, gateway JSON and unauthenticated WebSocket Hello passed both paths. No desktop launcher, account, authentication, voice signaling, UDP test through SOCKS5 or call. No private message or audio access. See [voice protocol](https://docs.discord.com/developers/topics/voice-connections).
- YouTube website, public oEmbed and thumbnail passed. The root of redirector.googlevideo.com returned HTTP 404 on both paths. This establishes HTTPS contact only. An independent real MDN MP4 delivered 32768 bytes with the expected header and type on both paths. This says nothing about YouTube segments.
- Optional bin/qa-portable/FlowDPI.exe --test --integration --proxy --playback loads the same public embedded clip aqz-KE-bpKQ muted in fresh signed-out Edge and Chrome sessions with and without a proxy. All four attempts returned 150. None reported buffering or advancing playback time. [YouTube documents 150 as equivalent to 101](https://developers.google.com/youtube/iframe_api_reference#onError), an embedding restriction. A proxy-specific failure is unsupported by these controls. Common headless behavior, network environment and account requirements were not independently isolated. No authenticated test, ordinary watch-page playback, DRM or restriction workaround was attempted. This failed playback observation is outside the automated pass total.

## Performance sample

Windows x64, 12 logical processors. CPU normalized to machine capacity. WPF --bench with the local lab used 0.007% CPU and 141.8 MiB working set during 20 seconds idle. Ten seconds of direct monitoring used 1.483% and 163.1 MiB. Direct diagnostics took 196.6 ms. Test window close took 7.8 ms. Browser resources excluded.

Native startup 90.6 ms, greeting 0.61 ms, shutdown 1.75 ms. No measurable CPU increase over 1.81 s idle, 6.64 MiB working set. During 150 local sample groups over 1.52 s the engine used 2.41% CPU. Local comparison 274 ms, crash repair 1609 ms and rollback 1726 ms including the new cooldown. Single-host measurements are not performance guarantees.

## Archived FlowDPI 0.3.0 Preview

## Проверка выпуска

Windows x64, 12 логических процессоров. Полная сборка с установленным Edge — 73 автономные и 32 интеграционные проверки. Диагностическая — 73 и 11. Проверены два языка, обе темы, запуск через трей, восстановление после завершения дочернего процесса и выход во время мониторинга. Данные локального стенда не подтверждают обход блокировок.

## Reproduction and limits

Run ./build.ps1 -Integration and repeat with -DiagnosticOnly. The full suite uses a real pinned engine. When system Edge is installed, two headless sessions compare normal loopback bypass against the dedicated proxy settings. With Edge 159.0.4402.78 the local control classified Direct and Proxied respectively. No end-to-end manual browsing claim. Loopback HTTPS and WSS used the pinned lab certificate. CDN HEAD through the proxy succeeded locally and stopped working after shutdown. The production adapter was used to compare both profiles, force two HTTP 503 responses, roll back and revalidate. A terminated child was replaced with a different PID. The second repair request was rejected. No orphaned managed proxy was observed.

Run bin/qa-portable/FlowDPI.exe --smoke with a fresh directory argument for 14 page renders plus two active screens and tray recovery. Use --bench with another directory for lab timing. Optional --test --integration --proxy --playback requests a public muted player in a separate headless browser. This records a diagnostic outcome outside the automated pass total. It is never required for offline local checks. Headless results may differ from interactive sessions.

## Public observations

A runner using the production sources tested direct access, Compare, explicit activation and cleanup on one network. Both profiles passed in 3607 ms total. Standard averaged 238 ms across the two HTTPS sample medians, compact8 237 ms. The latter was selected. A 1 ms difference does not establish a performance advantage. The direct sample was 244 ms and the last confirmed proxy sample 237 ms. Port release succeeded. No blocked control, so no bypass claim.

| Check | Result |
| --- | --- |
| Discord site, gateway API and unauthenticated WebSocket Hello | Passed both paths |
| Desktop app, authentication, signaling, UDP, audio call | Unverified, UDP disabled |
| YouTube website, oEmbed and thumbnail JPEG | Passed both paths |
| Google Video redirector root | HTTP 404 both paths, HTTPS response only |
| YouTube embedded player | Error 150 on M7lc1UVf-VE and aqz-KE-bpKQ. No positive buffer, playback or stability evidence. See [YouTube API errors](https://developers.google.com/youtube/iframe_api_reference#onError). |
| Direct HTTP/3 lab test | Inconclusive |

## Performance

Single-run observations on this host. CPU is normalized by logical CPU count, memory is working set. Test WPF with local lab over 20 seconds idle used 0.137% and 146.1 MiB. Direct monitor over 10 seconds used 1.223% and 165.9 MiB. Direct diagnostic duration was 161.5 ms. Test window close took 6.9 ms.

The separate native engine had no measurable CPU increment over 1.81 seconds idle and used 6.66 MiB. During 150 local sample groups it used 2.30% over 1.53 seconds. Engine startup took 95.9 ms and the SOCKS greeting 0.45 ms. Local comparison took 216.7 ms, rollback 218.8 ms and repair after exit 108.5 ms. Shutdown took 1.59 ms. These measurements exclude time waiting for the next monitor pass. Edge memory is separate.

## Archived FlowDPI 0.2.0 Preview

## Проверка на Windows x64

Локальный прогон полной сборки — 71 автономная проверка и 22 интегционные. Версия без движка пропускает 11 проверок реального прокси. Дополнительная сверка исторических файлов WinDivert не входит в эти числа. Тестовые адаптеры применяются только для проверки логики. Сетевой стенд на loopback использует HTTPS и WSS с временным сертификатом, закреплённым только в тестовой сборке.

1. Run ./build.ps1 -Integration and inspect PASS lines. Test a pinned child, exclusive port conflict, PID ownership, SOCKS greeting, real TLS, HTTPS and WSS. After shutdown the same routed probes must fail while direct lab access works. Force the owned child to exit and verify notification. Start on 127.0.0.2, observe HTTP 503 then recovery, stop and rebind. The direct HTTP/3 experiment was inconclusive.
2. Run bin/qa-portable/FlowDPI.exe --smoke with a fresh output directory argument. Seven pages in each of two languages, light and dark themes, tray restore, cancellation, verified proxy and exit during an active session passed. Manual long-run, accessibility and OS matrix tests remain open.
3. For public comparison use Diagnostics and then explicit mode on the same connection. No account or media playback. A separate local runner linked the production sources and logged only result flags and timings. Direct and proxy both succeeded. Lower median of successful service requests was 247 ms direct and 220 ms in the final proxy sample. Different conditions and caches preclude a speed or bypass conclusion.

| Service | Passed on both paths | Unverified |
| --- | --- | --- |
| Discord | Site, gateway discovery JSON, WSS Hello before Identify | Desktop, authentication, voice signaling, UDP, call |
| YouTube | Site, oEmbed video metadata, JPEG thumbnail header | Data API, media CDN segments, playback, stability |

DNS checks use Windows separately. A Microsoft HTTPS request serves as a control. No capture, credentials or message inspection. A future blocking test needs a repeatable failed baseline, a verified routed success and a repeated control under the same conditions.

## Performance sample

Windows x64, 12 logical CPUs. Process CPU divided by elapsed time and logical processor count. Values rounded. Zero means no measurable CPU increment. Single-host measurements, no guarantees.

- Native child including integrity and version checks started in 93.3 ms. Local SOCKS greeting took 0.78 ms, first routed lab sample 89.8 ms and stop 2.89 ms. Idle over 1.81 s was 0% CPU and 5.36 MiB working set. During 150 consecutive local sample groups over 1.62 s the child used 1.77% CPU and 5.42 MiB working set.
- WPF test build with local server (--bench, separate directory) used 0% CPU and 137.7 MiB working set over 20 s idle. Direct monitoring over 10 s used 1.52% and 165.1 MiB. One direct diagnostic took 424 ms, 93.75 ms process CPU, 170.6 MiB working set. Window closed in 10.6 ms. These measurements include the fixture and UI, separate from the native child.

## Archived FlowDPI 0.1.3 Preview · 28.12.2026

Windows x64 10.0.26300, 12 логических процессоров. SDK 10.0.405, .NET Desktop 10.0.16. Тестовые сборки используют FlowTests=true.

## Проверки

- **62/62 автономных.** Сохранены 39 базовых проверок. Дополнительно проверены совместимость двух адаптеров, недоступность и неподтверждённая готовность драйвера, конфликт, целостность зависимости, дубликаты, отказ инициализации, очистка при ошибке остановки, повторная очистка, приоритет истории, разделение сетей и профилей, откат с возвратом к исходному адаптеру, лимит попыток и поддержка старых записей. Эти сценарии используют тестовые адаптеры и очереди результатов.
- **13/13 интеграционных.** Два локальных TCP-сценария, остановка тестового процесса и его потомка, чтение состояния службы, отказ входа --worker, обмен UDP, HTTPS с WebSocket, TLS, ответ 503, повторная проверка прямого доступа и два SHA-256 WinDivert. Без аргумента --verify выполняются 11. Проверенные процессы не были сетевыми движками.
- **WPF.** Семь экранов на двух языках, светлая и тёмная темы, скрытие и открытие, команды трея, отмена и повторное включение. Тест инициировал выход во время активной проверки и подтвердил отсутствие активного сеанса после закрытия. Код выхода 0.
- **Статическая проверка.** Повторно сверены 36 записей ранее загруженного архива WinDivert, PE AMD64, хеши DLL и SYS, подпись драйвера, тексты лицензий и контрольные суммы из списка Zapret v72.13. Не загружались драйверы и сторонние движки.

На loopback подтверждены TCP, TLS, HTTPS, WebSocket и обмен UDP. После снятия локального 503 тот же контроллер подтвердил доступ за 8,31 мс без паузы мониторинга в одном прогоне. Это не время восстановления с реальным движком. HTTP/3 не согласован (SocketException 0x800704D0). Содержимое сервисов задавалось стендом. Результаты не подтверждают публичный DNS, вход, голос Discord, медиапоток YouTube или обход фильтрации.

## Ресурсы

Один запуск --bench с окном WPF и локальным сервером в процессе. CPU нормирован на 12 потоков.

| Этап | Время | CPU | Рабочий набор |
| --- | ---: | ---: | ---: |
| Простой стенда | 20,00 с | 0,013% | 133,1 МиБ |
| Прямая проверка | 330 мс | 9,073% | 154,1 МиБ |
| Мониторинг | 10,00 с | 1,354% | 164,9 МиБ |
| Диагностика | 313 мс | 2,909% | 170,8 МиБ |

Остановка мониторинга около 59 мс с шагом опроса 50 мс. Событие закрытия через 11,2 мс. Нагрузка кандидатов не измерялась. Отдельная проверка обычной переносимой версии описана в DEVELOPMENT_STATE.md.

## Воспроизведение и ограничения

В чистой копии с PowerShell 7 используйте ./build.ps1 -Integration. Затем bin/qa/FlowDPI.exe --test --integration --verify <локальная-папка-x64> с перенаправлением в Out-Host. Отдельно выполните --smoke и --bench с разными новыми тестовыми каталогами. Verify-Dependencies.ps1 работает только с существующими проверочными материалами. Не восстанавливайте архив из карантина.

Для реального допуска нужны чистые Windows 10 и 11, согласованный стенд, утверждение зависимостей, согласие на любые привилегированные операции, проверка маршрутизации и сверка состояния сети до, во время и после каждого теста. Проверка реальных движков, драйвера, Windows 10, обновлений и GitHub Actions остаётся открытой.
