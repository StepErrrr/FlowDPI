# ByeDPI v0.17.3 on Windows x64

Движок запускается по явному выбору пользователя. Работает локальный SOCKS5 для TCP. Проверка доступности не доказывает обход DPI.

[Official stable tag reviewed](https://github.com/hufrea/byedpi/releases/tag/v0.17.3) · [CLI](https://github.com/hufrea/byedpi/blob/v0.17.3/README.md) · [Makefile](https://github.com/hufrea/byedpi/blob/v0.17.3/Makefile) · [MIT](https://github.com/hufrea/byedpi/blob/v0.17.3/LICENSE).

The upstream Windows builds cover x86 and x64. This adapter accepts only the pinned x64 build. Sources use C99, MinGW and Winsock libraries ws2_32 and mswsock. No service, driver, privileged broker or installer. See dependencies.json for commit, source tar, [Zig archive](https://ziglang.org/download/index.json), executable and license SHA-256 values. Upstream prebuilt archive metadata is retained separately. We did not use that binary.

## Reproduction on Windows

Use fresh directories outside the project. Get the Zig 0.14.1 Windows x86_64 ZIP at the compiler URL in dependencies.json. Compare with the official index. With PowerShell 7, Git and Windows tar available, from the project directory run

~~~powershell
git clone --branch v0.17.3 https://github.com/hufrea/byedpi.git ../byedpi-src
git -C ../byedpi-src fsck --full
./Build-ByeDPI.ps1 ../byedpi-src ../zig-x86_64-windows-0.14.1.zip ../native-check
~~~

The script verifies the compiler ZIP, compiler executable and LF git archive before compilation. It checks the result without running it. Compare a second build in a fresh directory. Leave protection enabled. Scan the result with Defender. Stop on any alert or mismatch. After a clean scan copy only ciadpi.exe into a fresh engine directory under the project. Run ./build.ps1 -Integration. The final stripped builds matched across three directories on this host. Earlier debug metadata varied. This establishes local repeatability only. Git tag resolution and repository consistency checks do not authenticate the author independently.

## Contract

The compiled SHA-256 pin is 08AFE6468FC88DFB10E7B5EF1933F9478C496257111EC3C706283531D16BB122 for 104960 bytes. Reject missing, modified, linked or unexpected companions. Hold a read lock and require --version to return 17.3 within 3 s. Check port availability before launching. Use --ip with 127.0.0.1 or 127.0.0.2, --port with 1024–65535, --no-udp and --max-conn with 256 or 64 and --buf-size with 16384 or 8192 respectively. These are capacity and buffer choices. No desynchronization profile is selected. Upstream wildcard defaults are never used.

The child runs under the user with a restricted environment. A Windows job closes on shutdown. Require an unambiguous IPv4 listener owned by the process and a successful SOCKS5 greeting within 5 s. Check ownership around routed probes. Unexpected exit cancels monitoring. Stop closes the job and waits for exit. Raw process output is discarded after error classification. No automatic downloads or arbitrary commands.
