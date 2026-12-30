# 1.0.0 RC 1 · per-user install / установка для текущего пользователя

Close other versions via the tray. Install separately or extract the portable package to a new directory. See README.md for one-time import. Uninstallation retains the verified archive and preferences. To roll back, close RC 1 and start the old version with its original database.

Закройте другие версии через трей. Установите отдельно или распакуйте Portable в новую папку. Выполните однократный импорт по README.md. Удаление сохраняет архив и настройки. Для отката закройте RC 1 и запустите прежнюю версию с её базой.

Profiles / Настройки: %LOCALAPPDATA%\StepErrrr\FlowDPI-100-RC1\profiles.db
## Troubleshooting / Устранение неполадок
Keep Fix 3 installed. For a profile migration close both versions, back up profiles.db in %LOCALAPPDATA%\StepErrrr\FlowDPI-092-Fix3 and copy only into an empty FlowDPI-100-RC1 directory alongside it before first launch. Stop if SQLite sidecars (-wal, -shm, -journal) exist. Never overwrite an existing database. Both RC editions share this user data.
If the filter is busy, exit the owning app normally. Leave unfamiliar drivers alone. For partial service access inspect health.log and Diagnostics. Local UDP checks do not prove voice delivery. Leave VPN and antivirus protections intact.

До первого запуска закройте обе версии и сохраните копию profiles.db из папки Fix 3 выше. Переносите базу только в пустую соседнюю папку FlowDPI-100-RC1 при отсутствии файлов -wal, -shm и -journal. Обе редакции RC используют одну базу.
Если фильтр занят, штатно закройте его владельца. Не удаляйте чужие драйверы. При частичном доступе проверьте «Диагностику» и health.log. Локальная проверка UDP не подтверждает передачу голоса. Оставьте VPN и антивирус включёнными.
