# FlowDPI 0.7.0 Preview

Локальные данные этой версии хранятся отдельно в `%LOCALAPPDATA%\StepErrrr\FlowDPI-070-Preview\profiles.db`. История 0.6.1 не импортируется. Для восстановления прежней версии завершите Preview через трей, дождитесь отключения движка и запустите 0.6.1.

«Сети» показывает последние 24 сохранённых наблюдения для каждого пути, число сбоев, кратковременных ошибок и медиану времени ответа HTTPS. Одинаковые результаты в течение двух минут объединяются. Это статистика сохранённых проверок, а не процент доступности за всё время. Вкладка «История» показывает затронутый сервис и результат восстановления.

Для сборки этой редакции на Windows x64 с .NET 10 SDK используйте `dotnet publish FlowDPI.csproj -c Release --self-contained -p:NativeKit=true -p:YouTubeAlt12=true -p:FlowTests=false -p:DebugType=None -o portable/FlowDPI`. В каталог portable рядом с FlowDPI положите неизменённый официальный ZIP из комплекта. Для запуска откройте FlowDPI.exe. Унаследованный build.ps1 без параметров собирает другую редакцию.

«Авто» проверяет прямой доступ. При повторном сбое доступен только защищённый ALT12. Нажатие «Запустить ALT12 до остановки (UAC)» повторяет проверку и запрашивает подтверждение Windows, если проблема сохраняется. WinDivert может затронуть другие приложения. Успешные проверки продлевают сеанс до остановки. Если нет подтверждений пять минут, рабочий процесс завершает сеанс. После повторного сбоя выполняются одна попытка восстановления и при необходимости откат на прямое подключение.

Ручной ByeDPI доступен в «Настройки → Расширенные настройки». Сборка использует NativeKit=true и YouTubeAlt12=true. Проверка сайтов не подтверждает воспроизведение или голос.

В «Настройках» выберите [официальный ZIP Flowseal 2.0.0](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0). Кнопка «Начать тест (UAC)» запускает один сеанс general с правилом YouTube ALT12 до пяти минут. Пока он активен, доступны YouTube, Discord Desktop и проверка сокетов. Discord остаётся открытым после остановки. Подробности в [протоколе проверки](REAL_NETWORK_VALIDATION.md).

In Settings choose the official Flowseal 2.0.0 ZIP. Start trial (UAC) requests elevation once for up to five minutes. Stop leaves Discord open. The browser test measures 60 seconds of player progress. Verify decoded frames, network path and voice separately. See [validation](REAL_NETWORK_VALIDATION.md).

Для запуска в один клик выберите ByeDPI, остановите прокси и откройте «Приложения». Включите Chrome или Edge, выберите «На кнопку питания» и подтвердите выбор. Затем кнопка на главной проверит доступ и откроет временное окно. Остановка закроет его вкладки. «Отвязать кнопку питания» возвращает обычный запуск. Проверка метаданных YouTube не гарантирует воспроизведение.

For one-click launch, stop the proxy and select ByeDPI. In Applications enable Chrome or Edge and confirm Use power button. Start checks access and opens a temporary window. Stop closes its tabs. Unlink power button restores normal startup. YouTube metadata success does not establish playback.


Your network. Your flow.

## Русский

В «Настройках» выберите сервисы сравнения. В «Истории» доступны отдельные сеансы, медианы, доли успеха и интервалы. Прогрев исключён. [Методика](BENCHMARK_METHODOLOGY.md) · [Приложения](APPLICATION_COMPATIBILITY.md)

**Обход DPI не подтверждён.** В доступной сети контрольные сайты открывались через VPN без SOCKS5. Для воспроизводимой проверки выберите ByeDPI → «Сравнить профили» до запуска. Тест использует прямое соединение и локальный прокси. «История» показывает этапы DNS, TCP, TLS и HTTP. Кнопка экспорта сохраняет обезличенный JSON после подтверждения. Подробности в [методике](REAL_NETWORK_VALIDATION.md) и [формате данных](TEST_EVIDENCE_FORMAT.md).

Windows 10 1809+ и 11 x64, .NET 10 включён. Сверьте SHA-256 архива, распакуйте в новую папку своего пользователя и откройте FlowDPI.exe без повышения прав. Приложение и движок не подписаны. Язык меняется в настройках.

1. В режиме «Диагностика» кнопка питания включает прямой мониторинг. На странице «Диагностика» доступны разовые прямые проверки.
2. В полной сборке выберите ByeDPI · SOCKS5 на главной и нажмите кнопку питания. Дождитесь подтверждения соединения. Адрес по умолчанию — 127.0.0.1, порт — 1080. Чтобы изменить их, остановите мониторинг и откройте настройки.
3. Только совместимые клиенты с явно заданным SOCKS5 используют этот порт. Порт доступен локальным пользователям без пароля. Отключите прокси в клиенте перед остановкой FlowDPI. При сворачивании в трей процесс может продолжать работу. Для завершения выберите выход в меню трея.

**Браузеры.** Перед запуском можно сравнить профили. Сравнение отправляет запросы напрямую и через SOCKS5. Затем включите ByeDPI, перейдите в «Приложения», включите нужный браузер и нажмите «Проверить» или «Открыть». Поддерживаются системные установки Microsoft Edge и Google Chrome. Кнопка «Добавить приложение» принимает только проверенные системные EXE этих браузеров. Остановка, смена сети и восстановление закроют управляемые окна вместе с вкладками.

Проверяется маршрут одного контрольного запроса. Для отдельной проверки видео выберите «Тест видео YouTube» на открывшейся странице и запустите плеер. Код 150 означает ограничение встраивания. Тест 32 КиБ MP4 с MDN проверяет передачу медиаданных с другого сайта.

История и удаление отдельных профилей доступны в разделе «Сети». Одно автоматическое восстановление на запуск. Сравнение не запускается в фоне.

Архив diagnostics не содержит движка. Доступность сайтов не подтверждает обход блокировок, голос Discord или воспроизведение YouTube. UDP выключен. Автоматической маршрутизации приложений и всей системы нет. Не восстанавливайте архив Zapret из карантина.

## English

All three routes passed equally many requests after warm-up. Select test services in Settings and review each session in History. No independently confirmed filtering was available. See [validation](REAL_NETWORK_VALIDATION.md) and [report schema](TEST_EVIDENCE_FORMAT.md). History offers local opt-in export while stopped.

Extract the unsigned x64 ZIP into a new user-owned folder after checking its digest. Open FlowDPI.exe as a standard user. Windows 10 1809+ or 11 is required. The .NET runtime is included. Select English in Settings.

Diagnostics starts direct monitoring. The Diagnostics page also offers a single direct test. In the full build choose ByeDPI on Home, press power, wait for verification and configure a compatible SOCKS5 client explicitly. Default 127.0.0.1 port 1080. Stop before editing Settings. Any local user can use the unauthenticated listener. Remove the client setting before stopping. Use Exit in the tray to quit. The diagnostics ZIP omits the native engine.

No global or automatic app routing, UDP, verified voice, playback or demonstrated DPI bypass. Public probes disclose your IP to destinations. Local preferences and history live in %LOCALAPPDATA%\StepErrrr\FlowDPI\profiles.db. Manual GitHub updates are optional. No telemetry.

Before starting, Compare profiles optionally tests two isolated configurations. Use Applications to select installed Edge or Chrome, enable a profile, test its route or launch a dedicated window. A browser test checks two local requests and a fixed FlowDPI HTTPS relay. Other tabs and destinations are unverified. The comparison uses direct and proxy controls. An independent 32 KiB media probe contacts MDN. The managed browser closes on stop, restart or network change. The optional player test reported error 150 on this host. See [Smart routing](SMART_ROUTING.md), [Adaptive engine](ADAPTIVE_ENGINE.md) and [Network DNA](NETWORK_DNA.md).

## Build

Use PowerShell 7 and .NET SDK 10.0.405 on Windows x64 in a clean checkout. Run ./build.ps1 -Integration -DiagnosticOnly for the engine-free package. For the full ZIP first follow [native build instructions](BYEDPI_INTEGRATION.md), then run ./build.ps1 -Integration. The source archive omits native binaries. Use ./build.ps1 -Integration -Both to create both ZIPs from one tested full build. Output goes to dist. Use a fresh output directory per build. Setup.iss is historical.

See [QA](QA.md), [routing](ROUTING_RESEARCH.md), [security](SECURITY.md), [architecture](ARCHITECTURE.md) and [notices](THIRD_PARTY_NOTICES.md).
