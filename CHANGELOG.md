## 1.0.0-rc.1
Isolated user data, matching installer and app sign-in setting, opaque backdrop option, concurrent manual checks and a local UDP echo check. No ALT12 rule changes.
Отдельная база, единый автозапуск, непрозрачный фон и параллельная ручная диагностика с локальной проверкой UDP. Правила ALT12 сохранены.
# 0.9.2 Fix 3

Parallel diagnostics, bounded recovery and separate service results. При частичном доступе ALT12 сохраняется. Повторные запросы ограничены, время операций фиксируется локально.

# 0.9.2 Fix 2

ALT12 startup now identifies VPN, network, driver and process conflicts separately. Запуск защищён от повторных попыток. Состояние движка отделено от доступности сервисов. Старые пустые каталоги с GUID не удаляются.

# 0.9.2 Fix 1

Persistent verified Flowseal import. Однократный импорт ALT12 с проверкой SHA-256 и восстановлением после перезапуска. Правила без изменений.

# 1.0.0 · Unreleased / Не выпущено
Release preparation only. Updated migration guidance, evidence and publication checklist. No runtime, driver or ALT12 changes.

Обновлены инструкция перехода, статус проверок и условия публикации. Приложение, драйвер и профиль ALT12 не изменены.

# 0.9.2 RC 1

Internal RC designation only. Присвоен статус RC 1 без изменения приложения или ALT12.

# FlowDPI 0.9.2 Validation · StepErrrr

- Trial logs now identify the application assembly by version and SHA-256. Журнал фиксирует сборку до проверки среды.
- Separate per-user install and database. Правила ALT12 сохранены.

## 0.9.1 Validation

- Reject duplicate manifest fields and clean up failed downloads. Отдельная проверка переноса профилей.

# FlowDPI 0.9.0 Validation

- Mica with opaque and high-contrast fallback, shared templates and finite animations. Интерфейс поддерживает контрастные темы, непрозрачный фон и ограниченные по времени анимации.
- Per-user x64 setup and portable staging. Установщик для текущего пользователя и отдельная база.
- Signed update manifest verification with pinned keys. Обновления без закреплённого ключа отключены.
- The protected ALT12 rule is unchanged. Архив Flowseal поставляется отдельно.

## 0.5.1 Preview

Stock general profile interpreter for the external Flowseal archive, physical-interface trial, independent desktop and media checks, verified legacy cleanup. Live compatibility pending.

# FlowDPI 0.5.0 Preview

Optional, manually approved Flowseal 2.0.0 TLS trial with package verification and bounded cleanup. No automatic elevation, driver distribution or compatibility claim.

# FlowDPI 0.4.4 Preview

Added optional power button browser activation, independent browser and .NET diagnostics, timed buffering feedback and playback-based profile selection. YouTube playback and Discord Voice remain unverified.

# FlowDPI 0.4.3 Preview

Added opt-in browser comparison using [ByeDPI v0.17.3 TLS record profiles](https://github.com/hufrea/byedpi/blob/v0.17.3/README.md), scoped storage and native TLS timeout classification. No new runtime or driver.

# 0.4.2 Preview

- First-run local proxy selection with diagnostics fallback. Separate network histories by tunnel detection. Show and export per-request outbound interface category. Rechecked after TLS to avoid premature TCP lookups.

Balanced benchmark with separate warm-ups, scoped history, normalized scoring, Wilson intervals, P95 guard, independent last browser acknowledgement, startup fault history and stalled listener tests. Previous support values were independent, not additive. No verified DPI circumvention.

# 0.4.1 Preview

Added seven-round controlled validation with staged DNS, TCP, TLS and HTTP records, confidence-weighted configuration selection, recovery causes, per-browser acknowledgement checks and opt-in JSON export. Two public runs were already accessible directly. No claim of DPI effectiveness.

# 0.4.0 Preview

Adds Applications with signed system Edge and Chrome discovery, separate launch and test sessions, opt-in routing profiles and direct-path detection. Adds paired controls, cost-aware scoring, switch thresholds, SOCKS greetings and recovery cooldown. Separates MP4 sample delivery from YouTube player outcomes. See QA.md for coverage.

# 0.3.0 Preview

Adds a dedicated Edge window, route proof by TCP owner, direct detection, isolated profile comparison, one bounded repair with rollback, per-network deletion, failure counts and latency summaries. Adds CDN HEAD and optional YouTube player events. Maintains diagnostic-only packaging. Voice, playback and DPI bypass remain unconfirmed.

# 0.2.0 Preview

Added opt-in ByeDPI SOCKS5 for TCP, loopback settings, verified startup and exit handling, explicit route history, oEmbed checks, bilingual status and separate full and diagnostics ZIPs. No system routing or UDP. See QA.md for actual coverage.

# 0.1.3 Preview

Added a registry for compiled adapters, capability and readiness checks, isolated observation history, two-sample route checks and cleanup ownership. Added engine availability and session state to Diagnostics. Extended the local suite with switching, rollback, unsupported configuration, initialization failure and shutdown checks. Documented four candidates and an independent Windows design. Diagnostic-only distribution remains in effect.

# 0.1.2 Preview

Diagnostic-only portable release candidate. Removed elevated engine startup and blocked the worker entry. Added a bilingual quarantine notice, a dependency manifest, offline provenance checks, signed runtime verification, an allowlist for packaging, a concurrency guard, update URL validation and local TLS, WebSocket, UDP and recovery tests.

# 0.1.1 Preview

Separated direct monitoring from engine state. Added deeper transport diagnostics and test-only mocks. Native integration was not validated.

# 0.1.0 Preview

First WPF desktop preview with bilingual UI, tray, local profiles and a per-user installer.
