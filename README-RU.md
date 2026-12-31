<p align="center">
  <img src="docs/brand/flowdpi.svg" width="100%" alt="FlowDPI · Windows x64 · StepErrrr">
</p>

<p align="center">
  <strong>Русский</strong> &nbsp;·&nbsp; <a href="README.md">English</a>
</p>

<h3 align="center">Проверяйте доступ к YouTube и Discord в одном окне</h3>
<p align="center">
  <strong>FlowDPI 1.1.0 · Smart Install Preview</strong><br>
  Тестовая версия без цифровой подписи. Установка и откат ещё не проверены.
</p>

<p align="center">
  <a href="https://github.com/StepErrrr/FlowDPI/releases/download/v1.1.0-smart.1/FlowDPI-1.1.0-smart.1-x64.exe"><img src="docs/brand/installer.svg" width="510" alt="Скачать установщик · Windows x64 EXE"></a>
</p>
<p align="center">
  <strong><a href="https://github.com/StepErrrr/FlowDPI/releases/download/v1.1.0-smart.1/FlowDPI-1.1.0-smart.1-win-x64.zip">Скачать Portable ZIP без установки</a></strong>
</p>
<p align="center">
  <a href="https://github.com/StepErrrr/FlowDPI/releases/tag/v1.1.0-smart.1">О выпуске</a> &nbsp; · &nbsp;
  <a href="https://github.com/StepErrrr/FlowDPI/releases/download/v1.1.0-smart.1/SHA256SUMS.txt">SHA-256</a> &nbsp; · &nbsp;
  <a href="https://github.com/StepErrrr/FlowDPI/releases/tag/v1.0.0">Стабильная версия 1.0.0</a>
</p>

[![FlowDPI Living Network Preview](docs/brand/living-network.png)](https://github.com/StepErrrr/FlowDPI/releases/tag/v1.1.0-smart.1)

## Первый запуск

**Windows 10 (от версии 1809) или Windows 11 · x64.** Оба варианта включают .NET.

> [!IMPORTANT]
> Для ALT12 нужен один активный адаптер Ethernet или Wi-Fi с IPv4 и прямой выход в интернет. VPN, туннель, прокси или запущенный INCY блокируют запуск даже при настроенных исключениях. Если для работы нужен VPN, используйте для FlowDPI отдельный ПК.

1. Сверьте SHA-256 скачанного файла, закройте FlowDPI через трей и сохраните копию профиля.
2. **EXE** — запустите установщик и откройте FlowDPI через «Пуск». **Portable** — распакуйте ZIP в новую папку и запустите `START.cmd`. В режиме **«Авто»** нажмите **«Подключить»**.
3. FlowDPI проверит локальный пакет ALT12. При необходимости приложение скачает [файл релиза Flowseal 2.0.0](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0) по HTTPS, сверит SHA-256 и проверит содержимое. Вручную импортировать архив не нужно.
4. Подтверждайте запрос Windows только при ожидаемом запуске ALT12. WinDivert может затронуть трафик других программ. Чтобы завершить сеанс, нажмите **«Отключить»**.

> [!WARNING]
> У FlowDPI.exe, FlowDPI.dll и ciadpi.exe нет подписи Authenticode. Если Windows заблокировала файл или обнаружила угрозу, остановитесь. Не отключайте защиту. [Подробнее о безопасности](SECURITY.md)

## Интерфейс

<table>
  <tr>
    <td width="50%"><a href="screenshots/rc1-ru.png"><img src="screenshots/rc1-ru.png" alt="Главное окно на русском языке, светлая тема"></a></td>
    <td width="50%"><a href="screenshots/rc1-en.png"><img src="screenshots/rc1-en.png" alt="Главное окно на английском языке, тёмная тема"></a></td>
  </tr>
  <tr>
    <td align="center">Светлая тема · Русский</td>
    <td align="center">Тёмная тема · Английский</td>
  </tr>
</table>

<sub>Снимки версии RC1. В 1.0.0 текст кнопок и порядок подключения изменились.</sub>

## Как читать статусы

| Раздел | Что показывает |
| --- | --- |
| Движок | По умолчанию выбран ALT12. В настройках можно включить проверку прямого доступа перед запуском. Экспериментальный ByeDPI включается вручную. |
| Сервисы | FlowDPI отдельно проверяет сайт и метаданные YouTube, API и Gateway Discord. Воспроизведение видео и голосовую связь нужно проверять отдельно. |
| Сеть | Профили хранятся на компьютере. Отклик HTTPS показывает время веб-запроса, по нему нельзя судить о задержке в игре или голосовом чате. |

<details>
<summary><strong>Что проверено в версии 1.0.0?</strong></summary>

Пользователь подтвердил на другом ПК без VPN запуск ALT12, воспроизведение YouTube, работу Discord и восстановление сети после отключения. Длительность видео и число декодированных кадров не измерялись. Отдельные журналы API и Gateway относятся к Auto 1. Для 1.0.0 нет отдельного замера Discord Voice. Результат зависит от сети.

</details>

<details>
<summary><strong>Обновление, профили и возврат к предыдущей версии</strong></summary>

Автообновления приложения отключены. Выйдите из FlowDPI через трей, сохраните старую версию и сделайте резервную копию профиля. Распакуйте новую версию в отдельную папку. Для отката закройте её и вернитесь к предыдущей папке с соответствующим профилем.

- Профиль 1.0.0 — `%LOCALAPPDATA%\StepErrrr\FlowDPI-100`
- Общий кэш движка — `%LOCALAPPDATA%\StepErrrr\FlowDPI\engines\Flowseal\2.0.0`

Диагностика обращается к внешним сервисам. [Установка и восстановление](INSTALL.md) · [Решение проблем](TROUBLESHOOTING.md)

</details>

## Исходники и лицензия

[Сборка](BUILD.md) · [Участие в проекте](CONTRIBUTING.md) · [Сторонние компоненты](THIRD_PARTY_NOTICES.md) · [Авторские права](COPYRIGHT) · [Бренд](TRADEMARK.md)

[Лицензия StepErrrr Source Available 1.1](LICENSE-RU.md) разрешает бесплатно пользоваться программой в личных целях, изучать её и изменять для себя. Для коммерческого использования и распространения копий или производных сборок нужно [письменное разрешение](COMMERCIAL.md) с учётом исключений раздела 4. Лицензии сторонних компонентов сохраняют силу.

Проект ведёт **StepErrrr** при участии OpenAI Codex. Для значка использован код System.Drawing, созданный Codex. Исключительные права на результат работы ИИ не заявляются.

**Контакт** · [step.errrr.contact@proton.me](mailto:step.errrr.contact@proton.me) для вопросов, лицензирования и конфиденциальных сообщений об уязвимостях.
