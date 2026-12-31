# Windows x64 · Installation and recovery / Установка и восстановление

**Условия запуска ALT12.** Используйте один активный физический адаптер Ethernet или Wi-Fi с IPv4, без VPN, туннелей и прокси. Запущенный INCY блокирует ALT12 даже при исключениях. Если VPN нужен для работы, используйте отдельный ПК с прямым доступом. Не отключайте защиту. Совместимость с INCY отложена до рассмотрения в 1.1.

**ALT12 requirements.** Use one active physical Ethernet or Wi-Fi adapter with IPv4 and no VPN, tunnel or proxy. Running INCY blocks ALT12 even with per-app exclusions. If you need a VPN, use a separate PC with direct access. Keep security protections enabled. INCY compatibility is deferred for consideration in 1.1.

Windows 10 version 1809 or later and Windows 11. Portable includes its own .NET runtime. The primary development package is FlowDPI-1.1.0-smart.1-x64.exe. Verify SHA-256, close FlowDPI from the tray, run setup as your Windows user and launch from Start. Setup is unsigned. Use Windows Installed apps for removal. Keep the previous version and back up %LOCALAPPDATA%\StepErrrr\FlowDPI-Living-Preview. Live installer and update testing is pending.

Optional portable installation

1. Choose the **win-x64.zip** file. In PowerShell use `Get-FileHash -Algorithm SHA256 -LiteralPath 'path-to-file.zip'` with your actual path. Compare all 64 characters against a trusted checksum. Stop on mismatch or a protection alert. No Authenticode signature is present.
2. Exit earlier versions from the tray. Keep the previous application folder and back up the entire closed profile folder. Extract to a **new empty local folder**. Do not merge directories.
3. Open START.cmd as a regular user and press Connect in Smart mode. Allow access to GitHub for first setup. Confirm UAC only for the expected ALT12 worker. WinDivert can affect other apps.
4. To roll back, exit through the tray. Reopen the previous build with its previous database. Never replace a live database. For removal, disable this copy's sign-in option, exit and remove only its extracted folder. Shared engine files and profile data remain.

## По-русски

Windows 10 версии 1809 или новее и Windows 11 x64. Среда .NET включена. Основной файл разработки — FlowDPI-1.1.0-smart.1-x64.exe. Сверьте SHA-256, выйдите из FlowDPI через трей, запустите EXE от обычного пользователя и откройте приложение через «Пуск». Установщик без подписи. Удаление через «Установленные приложения». Сохраните старую версию и копию %LOCALAPPDATA%\StepErrrr\FlowDPI-Living-Preview. Реальная установка и обновление ещё не проверены.

Дополнительный вариант Portable

1. Выберите **win-x64.zip**. В команде PowerShell выше подставьте путь к архиву. Сверьте все 64 символа SHA-256 по доверенному источнику. При несовпадении или предупреждении защиты остановитесь. Подписи Authenticode нет.
2. Закройте предыдущую версию через трей. Сохраните её папку и резервную копию всего закрытого профиля. Распакуйте архив в **новую пустую локальную папку**. Не объединяйте каталоги.
3. Запустите START.cmd обычным пользователем и нажмите «Подключить» в режиме «Авто». Для первой загрузки нужен доступ к GitHub. Подтверждайте UAC только для ожидаемого запуска ALT12. WinDivert может затронуть другие приложения.
4. Для возврата выйдите из новой версии через трей и запустите прежнюю с её исходной базой. Не заменяйте открытую базу. Для удаления выключите автозапуск этой копии, закройте её и удалите только её распакованную папку. Общий архив и данные профиля сохранятся.
