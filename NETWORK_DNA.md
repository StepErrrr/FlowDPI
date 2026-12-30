# Network DNA 2.0 · 0.4.1 · Локальные профили

Вкладка «Сети» показывает последние успешные параметры, число проверок и сбоев, задержку и вес наблюдений. Во вкладке «История» видны результаты сравнений и восстановления. Остановите мониторинг для удаления одной сети или всей истории. Удаление запрашивает подтверждение.

Windows network names, interface IDs and gateway addresses are used only in memory to produce a 64-bit truncated HMAC-SHA256 with a random local key. Six hex digits appear in the UI. Grouping and deletion use the full identifier. Similar environments can coincide and interface changes can split a network. An unknown network has no durable evidence.

The existing SQLite snapshot at %LOCALAPPDATA%\StepErrrr\FlowDPI\profiles.db stores up to 400 observations. A record contains the network digest, adapter, profile, service mask, UTC date, outcome, HTTPS time, recovery flag and optional trial marker and duration. Older records default to non-trial and unknown duration. Success counts, last success, stability and weight derive from this history. See ADAPTIVE_ENGINE.md. The data is local and unencrypted. No network names, account names, browsing history, playback URLs or voice are stored by the profile database.

New observations may include comparison outcome, direct baseline ms, a deadline flag, process CPU ms and working set KiB. Historical records without these fields stay unpaired. The most recent non-trial successful proxy plan is revalidated at next explicit startup if still eligible. See ADAPTIVE_ENGINE.md for failure handling. Weight n/(n+4) measures sample support only.

The same SQLite record now holds up to 210 stage readings in addition to aggregate history. Runs use random identifiers with UTC timestamps. See TEST_EVIDENCE_FORMAT.md. The encoded snapshot read limit is 512 KiB. An unknown network cannot contribute a paired comparison. Each completed comparison checks the profile again before commit. Deletion covers both readings and aggregate observations. Saved external files remain under user control.

Separate global application preferences store up to two validated browser IDs and enabled, disabled or removed state. They contain no paths, account names or launch arguments. Browser check times and measured routes remain in memory. Clearing network history does not change application preferences.

Deleting a network removes its observations. Clearing all observations rotates the local key. Neither action removes browser data or OS logs. No guarantee of forensic erasure.
