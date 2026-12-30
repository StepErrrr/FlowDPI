# FlowDPI 0.9.2 RC 1 · Windows x64 · StepErrrr

**Internal release candidate · Внутренний кандидат в релиз**

The maintainer accepted this build as RC 1. The installer, portable ZIP and source archive are byte-identical to Validation. The app still displays Validation. This status does not certify completion of all tests or authorize publication.

По решению автора сборка получила статус RC 1. Файлы установщика, Portable и исходников переименованы без изменения содержимого. В интерфейсе и внутри архивов сохранена надпись Validation. Открытые проверки до 1.0 перечислены в QA-RU.md. Публикация не разрешена.

## Original build · Исходная сборка
StepErrrr · Windows 10 1809+ / 11 x64

## English

This is an internal validation build. Keep 0.9.1 available. A public release has not been approved.

1. Extract the portable edition to a new local directory and run START.cmd, or use the per-user installer. Windows includes SQLite. The package carries its own .NET runtime.
2. Select **Smart → Start**. Direct HTTPS and service checks run first. The dashboard shows web availability, the current network and recovery state. HTTPS time does not measure voice latency.
3. If prompted, select the unmodified [Flowseal 2.0.0 ZIP](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0). The archive is external. Only the dedicated ALT12 button can request elevation. WinDivert affects the selected network interface and can affect other applications. Stop at any time using the power button or tray.
4. Manual ByeDPI is available under **Settings → Advanced settings**. Only configured clients use its local SOCKS5 endpoint. The app does not set a global Windows proxy.

Profiles and recent observations stay in a private local SQLite file. The app contacts public services during connectivity checks. VPN detection may prevent automatic mode. Voice and sustained video require separate verification.

## Русский

Это внутренняя проверочная сборка. Сохраните 0.9.1 для отката. Публичный выпуск не согласован.

1. Распакуйте Portable в новую папку на локальном диске и откройте START.cmd либо воспользуйтесь установщиком для текущего пользователя. Среда .NET входит в комплект.
2. Нажмите **Авто → Включить**. Сначала приложение проверит прямой доступ. На главной странице появятся текущая сеть, доступность сервисов и состояние восстановления. Отклик HTTPS измеряет время веб-запроса.
3. По запросу выберите оригинальный [ZIP Flowseal 2.0.0](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0). Архив поставляется отдельно. Только отдельная кнопка ALT12 запрашивает повышение прав. WinDivert может затронуть другие приложения на выбранном интерфейсе. Остановить сеанс можно в окне или трее.
4. Ручной ByeDPI доступен через **Настройки → Расширенные настройки**. Локальный SOCKS5 используется настроенными клиентами. Системный прокси Windows не меняется.

Профили и история остаются в локальной SQLite. Во время проверок приложение обращается к публичным сервисам. При обнаружении VPN автоматический режим может остановиться. Голос и длительное воспроизведение проверяются отдельно.

## Build / Сборка

Windows x64, PowerShell 7, .NET SDK 10.0.405. In a clean source tree run `./build.ps1 -Integration -SmartArchive <absolute-path-to-Flowseal-2.0.0.zip>`. The archive is required for verification and excluded from distribution. Build the installer from the same staging tree with Inno Setup 7.1.1 using `ISCC.exe Setup.iss`. Use a separate clean tree for each build.

[Installation and troubleshooting / Установка и устранение неполадок](INSTALL.md) · [Security / Безопасность](SECURITY.md) · [Changes / Изменения](CHANGELOG.md) · [License](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)
