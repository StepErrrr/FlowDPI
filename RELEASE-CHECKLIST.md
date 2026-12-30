# FlowDPI 1.0.0 · Release checklist / Условия выпуска

## Accepted / Принято
- [x] RC 1 verified against 13 recorded hashes. ALT12 and previous releases preserved. / Все 13 сумм RC 1 совпали. Правила и резервные копии сохранены.
- [x] User-confirmed YouTube, Discord, ALT12, WinDivert cleanup and route restoration without VPN. / Пользовательская приёмка сетевых функций выполнена.
- [x] RC 1 setup, repair, uninstall and profile retention. / Установка, восстановление и удаление RC 1 с сохранением профилей.
- [x] Local recovery, signed fixture, corrupt download rejection and database rollback. / Программные события питания, восстановление, тестовая подпись, отказ при повреждении и возврат базы.
- [x] Ephemeral staging key embedded in an isolated 0.9.1 build. The matching test signature passed and a foreign signer was rejected. / Одноразовый ключ проверен отдельно от издателя.
- [x] Distribution review and Windows warnings documented in [RELEASE-SECURITY.md](RELEASE-SECURITY.md). / Состав поставки, ограничения лицензий и предупреждения Windows описаны отдельно.

## Before Stable / До присвоения Stable
- [ ] Physical sleep and resume, Wi-Fi to Ethernet and back. Log recovery and driver state. [Procedure / Инструкция](WINDOWS-TRANSITIONS-RU.md). / Реальные сон и пробуждение, смена сети в обе стороны, восстановление и состояние драйвера.
- [ ] 16/30 Online intervals recorded, exit 0. Finish an uninterrupted stability run with duration, errors, memory, CPU and shutdown recorded. / Получены 16 из 30 интервалов. Для PASS нужен непрерывный 15-минутный прогон с завершением мониторинга.
- [ ] Pin the maintainer public key in a staging build. Sign the application and installer with Authenticode. Verify signatures and timestamps. / Закрепить открытый ключ в тестовой сборке, подписать приложение и установщик, проверить подписи и метки времени.
- [ ] Test an authenticated upgrade from an earlier key-pinned staging build on clean Windows. Test interruption, restoration and profile preservation. RC 1 itself only supports manual migration. / Проверить обновление с предыдущей тестовой версии с закреплённым ключом, прерывание и откат на чистой Windows. Для RC 1 переход ручной.

## Final packaging and publication / Финальная упаковка и публикация
- [ ] After acceptance update the version, UI labels, installer identity and profile path. Preserve RC 1. / После приёмки обновить версию, интерфейс, идентификатор установки и путь базы отдельно от RC 1.
- [ ] Verify the actual final installer, portable startup and uninstall. Recalculate hashes after signing. / Проверить итоговые пакеты и удаление. Пересчитать суммы после подписания.
- [ ] Confirm distribution rights and security contact, retain notices, obtain explicit publication approval. / Согласовать права на распространение, контакт для сообщений об уязвимостях и публикацию. Сохранить уведомления сторонних авторов.