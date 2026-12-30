# Installation, rollback and troubleshooting / Установка, откат и устранение неполадок

## 0.9.0 → 0.9.1

Install side by side. For manual migration exit both apps, back up the 090 database and copy profiles.db from FlowDPI-090-Validation to the empty FlowDPI-091-Validation directory under %LOCALAPPDATA%\StepErrrr before first launch. Do not copy if journal, WAL or SHM files remain. Never replace an existing profile.

Установите версии раздельно. Закройте обе программы, сделайте резервную копию базы 090. До первого запуска скопируйте profiles.db из FlowDPI-090-Validation в пустой каталог FlowDPI-091-Validation внутри %LOCALAPPDATA%\StepErrrr. При наличии journal, WAL или SHM отложите перенос. Существующую базу не заменяйте.

## English
- Verify the publisher and checksum before use. Local validation files are unsigned. Do not ignore security warnings. Exit other versions from the tray first. Extract all files together. Do not install over 0.9.0.
- The x64 installer uses a dedicated per-user directory. Desktop shortcuts and sign-in startup are optional. Setup neither starts the engine nor installs a driver. Re-running the same build repairs its files. Use Windows Installed apps to uninstall.
- Settings are retained in `%LOCALAPPDATA%\StepErrrr\FlowDPI-091-Validation\profiles.db`. Back up this directory while the app is closed. To roll back, exit and verify driver shutdown, then start the preserved 0.9.0 with its own database.
- **No connection:** check Windows connectivity and the Diagnostics page. Automatic mode requires a direct connection. Do not disable your VPN or Defender; use a separate test PC if needed.
- **Missing archive:** choose the original ZIP without extracting it, or put it beside START.cmd before starting. **Driver conflict:** stop the application that owns the existing driver. Never delete another application's driver. If cleanup is unconfirmed, avoid restarting the engine and keep the error code.
- **Updates disabled:** the validation build has no pinned publisher key. No installation occurs automatically.

## Русский
- Проверьте происхождение и контрольную сумму. Проверочные файлы без подписи издателя. Не игнорируйте предупреждения защиты. Закройте другие версии через трей. Распакуйте все файлы вместе в отдельную папку.
- Установщик x64 работает для текущего пользователя. Ярлык и запуск при входе необязательны. Драйвер при установке не загружается. Повторная установка восстанавливает файлы. Удаление выполняется через «Установленные приложения».
- Настройки остаются в каталоге базы, указанном выше. Копируйте его при закрытой программе. Для отката выйдите через трей, проверьте остановку драйвера и откройте сохранённую 0.9.0 с её собственной базой.
- **Нет доступа.** Проверьте подключение Windows и страницу «Диагностика». Для «Авто» нужна прямая сеть. При активном VPN используйте отдельный ПК, не отключая защиту.
- **Нет архива.** Выберите исходный ZIP без распаковки или положите его рядом с START.cmd перед запуском. **Конфликт драйвера.** Закройте программу, которой он принадлежит. Не удаляйте чужие драйверы. При неподтверждённой очистке сохраните код ошибки и не запускайте повторный сеанс.
- **Обновления отключены.** В этом варианте нет закреплённого ключа издателя. Установка автоматически не выполняется.
