# FlowDPI · StepErrrr

[Distribution review, signatures and Windows warnings / Лицензии, подписи и предупреждения Windows](RELEASE-SECURITY.md)
Windows x64 · 1.0.0 release preparation / Подготовка выпуска 1.0.0

**English.** The supplied binaries are 0.9.2 RC 1. They display Validation. No stable build has been issued. The user confirmed YouTube, Discord, ALT12 and network restoration without a VPN on the tested network. HTTP/3 failed there. Results can vary by network. RC 1 has no trusted update key. Keep the current installation for manual rollback. See [release checklist](RELEASE-CHECKLIST.md).

**Русский.** В комплекте 0.9.2 RC 1 с надписью Validation. Выпуск Stable отложен. Пользователь подтвердил работу YouTube, Discord и ALT12 без VPN, очистку WinDivert и восстановление сети. HTTP/3 на этом стенде не прошёл. Поддержка других сетей не гарантирована. Сохраните RC 1 и его базу для ручного отката. См. [условия выпуска](RELEASE-CHECKLIST.md).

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
