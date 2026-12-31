# FlowDPI 1.0.0 Portable · StepErrrr

**Условия запуска ALT12.** Используйте один активный физический адаптер Ethernet или Wi-Fi с IPv4, без VPN, туннелей и прокси. Запущенный INCY блокирует ALT12 даже при исключениях. Если VPN нужен для работы, используйте отдельный ПК с прямым доступом. Не отключайте защиту. Совместимость с INCY отложена до рассмотрения в 1.1.

Лицензия StepErrrr Source Available 1.1.

Windows 10 версии 1809 или новее и Windows 11, x64. Одно приложение, отдельные проверки Discord и YouTube, локальные сетевые профили и ручное обновление. Без установщика.

1. Выберите архив **win-x64.zip**. Сверьте SHA-256 с доверенной копией списка. Приложение не подписано Authenticode. Не обходите предупреждения защиты.
2. Закройте прежнюю версию через трей. Сохраните её папку и резервную копию закрытого профиля. Распакуйте весь ZIP в новую пустую папку.
3. Запустите START.cmd обычным пользователем и нажмите «Подключить» в режиме «Авто». Для первой загрузки нужен доступ к GitHub. Подтверждайте UAC только для ожидаемого запуска ALT12. WinDivert может затронуть другие приложения.

Архив Flowseal не входит в поставку. ByeDPI доступен вручную. Автоматические обновления отключены. Не распаковывайте поверх прежней версии. При сбое вернитесь к предыдущей папке с её исходной базой. Доступность сайта не подтверждает воспроизведение видео или передачу голоса. Результат зависит от сети.

Вопросы, разрешения и закрытые сообщения об уязвимостях — [step.errrr.contact@proton.me](mailto:step.errrr.contact@proton.me).

---

**ALT12 requirements.** Use one active physical Ethernet or Wi-Fi adapter with IPv4 and no VPN, tunnel or proxy. Running INCY blocks ALT12 even with per-app exclusions. If you need a VPN, use a separate PC with direct access. Keep security protections enabled. INCY compatibility is deferred for consideration in 1.1.

StepErrrr Source Available License 1.1.

Windows 10 version 1809 or later and Windows 11, x64. Separate Discord and YouTube checks, local network profiles and manual updates. Portable only.

1. Choose **win-x64.zip**. Verify SHA-256 against a trusted copy of the list. The executable has no Authenticode signature. Do not bypass security warnings.
2. Exit the previous version via its tray icon. Keep its folder and back up the closed profile. Extract the full ZIP into a new empty directory.
3. Open START.cmd as a regular user and press Connect in Smart mode. Allow access to GitHub for first setup. Confirm UAC only for the expected ALT12 worker. WinDivert can affect other apps.

Flowseal is supplied separately. ByeDPI remains manual. Automatic updates are disabled. Never extract over an existing installation. To recover, return to the previous folder and its original database. Website reachability does not establish playback or voice connectivity. Results depend on the network.

Questions, permissions and private vulnerability reports — [step.errrr.contact@proton.me](mailto:step.errrr.contact@proton.me).

## Проверки и ограничения / Validation and limitations

Пользователь подтвердил на другом ПК без VPN запуск ALT12, воспроизведение YouTube, работу Discord и восстановление сети после отключения в этой версии 1.0.0. Время воспроизведения и число кадров не измерены. Отдельных измерений Discord API, Gateway и Voice на этой сборке нет. Журнал Auto 1 подтверждает YouTube HTTPS, Discord API и Gateway только для Auto 1. FlowDPI.exe, FlowDPI.dll и engine/ciadpi.exe без подписи Authenticode. Архив исходников содержит готовый ciadpi.exe. Снимки в screenshots/ показывают RC1. Они иллюстрируют интерфейс и не подтверждают работу сервисов.

The user confirmed ALT12 startup, YouTube playback, Discord use and network restoration after disconnect on another PC without a VPN using this 1.0.0 build. Playback duration and frame counts were not measured. No separate Discord API, Gateway or Voice measurements are available for this build. The Auto 1 log confirms YouTube HTTPS, Discord API and Gateway only for Auto 1. FlowDPI.exe, FlowDPI.dll and engine/ciadpi.exe are unsigned. The source archive includes the compiled ciadpi.exe. The screenshots directory contains RC1 interface examples only, with no claims about service availability.

[Русский · RC1](screenshots/rc1-ru.png) · [English · RC1](screenshots/rc1-en.png)
