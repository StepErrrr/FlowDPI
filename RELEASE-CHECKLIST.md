# FlowDPI 1.0.0 · Release checklist / Условия выпуска

## Accepted / Принято
- [x] RC 1 verified against 13 recorded hashes. ALT12 and previous releases preserved. / Все 13 сумм RC 1 совпали. Правила и резервные копии сохранены.
- [x] User-confirmed YouTube, Discord, ALT12, WinDivert cleanup and route restoration without VPN. / Пользовательская приёмка сетевых функций выполнена.
- [x] RC 1 setup, repair, uninstall and profile retention. / Установка, восстановление и удаление RC 1 с сохранением профилей.
- [x] Local recovery, signed fixture, corrupt download rejection and database rollback. / Программные события питания, восстановление, тестовая подпись, отказ при повреждении и возврат базы.

## Before Stable / До присвоения Stable
- [ ] Physical sleep and resume, Wi-Fi to Ethernet and back. Log recovery and driver state. / Реальные сон и пробуждение, смена сети в обе стороны, восстановление и состояние драйвера.
- [ ] Finish an uninterrupted stability run with duration, errors, memory, CPU and shutdown recorded. / Завершить длительный прогон с замерами и штатным выходом.
- [ ] Pin the maintainer public key in a staging build. Sign the application and installer with Authenticode. Verify signatures and timestamps. / Закрепить открытый ключ в тестовой сборке, подписать приложение и установщик, проверить подписи и метки времени.
- [ ] Test an authenticated upgrade from an earlier key-pinned staging build on clean Windows. Test interruption, restoration and profile preservation. RC 1 itself only supports manual migration. / Проверить обновление с предыдущей тестовой версии с закреплённым ключом, прерывание и откат на чистой Windows. Для RC 1 переход ручной.

## Final packaging and publication / Финальная упаковка и публикация
- [ ] After acceptance update the version, UI labels, installer identity and profile path. Preserve RC 1. / После приёмки обновить версию, интерфейс, идентификатор установки и путь базы отдельно от RC 1.
- [ ] Verify the actual final installer, portable startup and uninstall. Recalculate hashes after signing. / Проверить итоговые пакеты и удаление. Пересчитать суммы после подписания.
- [ ] Confirm distribution rights and security contact, retain notices, obtain explicit publication approval. / Согласовать права на распространение, контакт для сообщений об уязвимостях и публикацию. Сохранить уведомления сторонних авторов.