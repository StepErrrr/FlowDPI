# FlowDPI 1.0.0 RC 1 · Windows x64 · StepErrrr
A single service failure keeps a healthy ALT12 running. Partial results are not a verified connection. Timings and failure stages are recorded locally without account, IP or browsing data.

Сбой одного сервиса не останавливает исправный ALT12. При частичном доступе статус остаётся ограниченным. Измеряется доступность сайта и метаданных YouTube. Воспроизведение видео требует отдельной проверки.

%LOCALAPPDATA%\StepErrrr\FlowDPI-100-RC1\health.log

ALT12 requires a direct network. A detected VPN blocks startup before UAC. A running engine does not confirm service connectivity.

Для ALT12 нужен прямой маршрут. При обнаружении VPN запуск остановится до UAC. Статус движка и доступность сервисов отображаются отдельно. Не завершайте чужие процессы и не удаляйте неизвестные драйверы.

**One-time ALT12 import.** Close the prior version from the tray. On a local drive select Settings → Import ZIP and choose [Flowseal 2.0.0 → Source code (zip)](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0). Alternatively place zapret-discord-youtube-2.0.0.zip beside START.cmd before the first launch. Keep the ZIP intact. A verified copy under the Windows user profile survives restarts and removal of the source file. Each driver launch still requires approval. ByeDPI stays manual and experimental.

**Установка ALT12 один раз.** Закройте предыдущую версию через трей. В «Настройки → Импорт ZIP» выберите оригинальный архив Flowseal 2.0.0 с локального диска. Ссылка выше. Также можно положить zapret-discord-youtube-2.0.0.zip рядом с START.cmd до первого запуска. Распаковывать его не нужно. После импорта исходный файл больше не требуется. На другом ПК выполните импорт для его пользователя. Запуск драйвера требует подтверждения. ByeDPI экспериментальный и включается вручную.

Engine / Пакет: %LOCALAPPDATA%\StepErrrr\FlowDPI\engines\Flowseal\2.0.0\zapret-discord-youtube-2.0.0.zip
SHA-256 D684DD566FF286A4C4FC5615E06455058859F01E98142E2853468A9509AC3D70

The package is not bundled. An invalid archive cannot replace a working package. After a deletion or corruption, import the original ZIP again. The installer and application are unsigned. This fix uses a separate settings directory. The previous version stays available.

Пакет поставляется отдельно. Если сохранённый ZIP повреждён или удалён, повторите импорт оригинала. Не отключайте защиту. Приложение и установщик без подписи. Версия Fix 3 хранит настройки отдельно, предыдущая версия доступна для отката.

## English

This is an release candidate. Keep 0.9.2 Fix 3 available. A public release has not been approved.

1. Extract the portable edition to a new local directory and run START.cmd, or use the per-user installer. Windows includes SQLite. The package carries its own .NET runtime.
2. Select **Smart → Start**. Direct HTTPS and service checks run first. The dashboard shows web availability, the current network and recovery state. HTTPS time does not measure voice latency.
3. If prompted, select the unmodified [Flowseal 2.0.0 ZIP](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0). The archive is external. Only the dedicated ALT12 button can request elevation. WinDivert affects the selected network interface and can affect other applications. Stop at any time using the power button or tray.
4. Manual ByeDPI is available under **Settings → Advanced settings**. Only configured clients use its local SOCKS5 endpoint. The app does not set a global Windows proxy.

Profiles and recent observations stay in a private local SQLite file. The app contacts public services during connectivity checks. VPN detection may prevent automatic mode. Voice and sustained video require separate verification.

## Русский

Это предварительная сборка 1.0.0. Сохраните 0.9.2 Fix 3 для отката. Публичный выпуск не согласован.

1. Распакуйте Portable в новую папку на локальном диске и откройте START.cmd либо воспользуйтесь установщиком для текущего пользователя. Среда .NET входит в комплект.
2. Нажмите **Авто → Включить**. Сначала приложение проверит прямой доступ. На главной странице появятся текущая сеть, доступность сервисов и состояние восстановления. Отклик HTTPS измеряет время веб-запроса.
3. По запросу выберите оригинальный [ZIP Flowseal 2.0.0](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0). Архив поставляется отдельно. Только отдельная кнопка ALT12 запрашивает повышение прав. WinDivert может затронуть другие приложения на выбранном интерфейсе. Остановить сеанс можно в окне или трее.
4. Ручной ByeDPI доступен через **Настройки → Расширенные настройки**. Локальный SOCKS5 используется настроенными клиентами. Системный прокси Windows не меняется.

Профили и история остаются в локальной SQLite. Во время проверок приложение обращается к публичным сервисам. При обнаружении VPN автоматический режим может остановиться. Голос и длительное воспроизведение проверяются отдельно.

## Build / Сборка

Windows x64, PowerShell 7, .NET SDK 10.0.405. In a clean source tree run `./build.ps1 -Integration -SmartArchive <absolute-path-to-Flowseal-2.0.0.zip>`. The archive is required for verification and excluded from distribution. Build the installer from the same staging tree with Inno Setup 7.1.1 using `ISCC.exe Setup.iss`. Use a separate clean tree for each build.

[Installation and troubleshooting / Установка и устранение неполадок](INSTALL.md) · [Security / Безопасность](SECURITY.md) · [Changes / Изменения](CHANGELOG.md) · [License](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)

## Интерфейс RC1 / RC1 preview
[Русский · светлая тема](https://github.com/StepErrrr/FlowDPI/blob/release/1.0.0-stable/screenshots/rc1-ru.png) · [English · dark theme](https://github.com/StepErrrr/FlowDPI/blob/release/1.0.0-stable/screenshots/rc1-en.png)
