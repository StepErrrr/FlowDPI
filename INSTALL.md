# Windows x64 · Installation and recovery / Установка и восстановление

Windows 10 version 1809 or later and Windows 11. Portable includes its own .NET runtime. No installer is provided.

1. Choose the **win-x64.zip** file. In PowerShell use `Get-FileHash -Algorithm SHA256 -LiteralPath 'path-to-file.zip'` with your actual path. Compare all 64 characters against a trusted checksum. Stop on mismatch or a protection alert. No Authenticode signature is present.
2. Exit earlier versions from the tray. Keep the previous application folder and back up the entire closed profile folder. Extract to a **new empty local folder**. Do not merge directories.
3. Start **START.cmd** or **FlowDPI/FlowDPI.exe** as a normal user. Follow [First launch](README.md#first-launch) for the separate Flowseal import.
4. To roll back, exit through the tray. Reopen the previous build with its previous database. Never replace a live database. For removal, disable this copy's sign-in option, exit and remove only its extracted folder. Shared engine files and profile data remain.

## По-русски

Windows 10 версии 1809 или новее и Windows 11 x64. Среда .NET включена. Установщика нет.

1. Выберите **win-x64.zip**. В команде PowerShell выше подставьте путь к архиву. Сверьте все 64 символа SHA-256 по доверенному источнику. При несовпадении или предупреждении защиты остановитесь. Подписи Authenticode нет.
2. Закройте предыдущую версию через трей. Сохраните её папку и резервную копию всего закрытого профиля. Распакуйте архив в **новую пустую локальную папку**. Не объединяйте каталоги.
3. Откройте **START.cmd** или **FlowDPI/FlowDPI.exe** как обычный пользователь. Отдельный импорт Flowseal описан в [README-RU.md](README-RU.md).
4. Для возврата выйдите из новой версии через трей и запустите прежнюю с её исходной базой. Не заменяйте открытую базу. Для удаления выключите автозапуск этой копии, закройте её и удалите только её распакованную папку. Общий архив и данные профиля сохранятся.
