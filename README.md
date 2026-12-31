<p align="center">
  <img src="docs/brand/flowdpi.svg" width="100%" alt="FlowDPI · Windows x64 · StepErrrr">
</p>

<p align="center">
  <a href="README-RU.md">Русский</a> &nbsp;·&nbsp; <strong>English</strong>
</p>

<h3 align="center">Check YouTube and Discord connectivity in one window</h3>
<p align="center">
  <strong>FlowDPI 1.1.0 · Smart Install Preview</strong><br>
  Unsigned preview. Installation and rollback have not yet been tested.
</p>

<p align="center">
  <a href="https://github.com/StepErrrr/FlowDPI/releases/download/v1.1.0-smart.1/FlowDPI-1.1.0-smart.1-x64.exe"><img src="docs/brand/installer.svg" width="510" alt="Download installer · Windows x64 EXE"></a>
</p>
<p align="center">
  <strong><a href="https://github.com/StepErrrr/FlowDPI/releases/download/v1.1.0-smart.1/FlowDPI-1.1.0-smart.1-win-x64.zip">Download Portable ZIP · no installation</a></strong>
</p>
<p align="center">
  <a href="https://github.com/StepErrrr/FlowDPI/releases/tag/v1.1.0-smart.1">Release notes</a> &nbsp; · &nbsp;
  <a href="https://github.com/StepErrrr/FlowDPI/releases/download/v1.1.0-smart.1/SHA256SUMS.txt">SHA-256</a> &nbsp; · &nbsp;
  <a href="https://github.com/StepErrrr/FlowDPI/releases/tag/v1.0.0">Stable 1.0.0</a>
</p>

[![FlowDPI Living Network Preview](docs/brand/living-network.png)](https://github.com/StepErrrr/FlowDPI/releases/tag/v1.1.0-smart.1)

## First launch

**Windows 10 (1809 or later) or Windows 11 · x64.** Both packages include the .NET runtime.

> [!IMPORTANT]
> ALT12 needs a single active Ethernet or Wi-Fi adapter with IPv4 and a direct connection. A VPN, tunnel, proxy or running INCY process blocks startup, even with app exclusions. If you need a VPN for work, use a separate PC for FlowDPI.

1. Verify the SHA-256 checksum, exit FlowDPI from the tray and back up your profile.
2. **EXE** — run setup and open FlowDPI from Start. **Portable** — extract to a fresh folder and run `START.cmd`. In **Smart** mode, press **Connect**.
3. FlowDPI checks the local ALT12 package. If needed, it downloads the [Flowseal 2.0.0 release asset](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0) over HTTPS and verifies its SHA-256 and contents. No manual import is required.
4. Approve the expected Windows prompt only if you intend to start ALT12. WinDivert can affect traffic from other apps. Press **Disconnect** to stop the session.

> [!WARNING]
> FlowDPI.exe, FlowDPI.dll and ciadpi.exe have no Authenticode signature. If Windows blocks a file or reports a threat, stop. Keep security protections enabled. [Security policy](SECURITY.md)

## Interface

<table>
  <tr>
    <td width="50%"><a href="screenshots/rc1-ru.png"><img src="screenshots/rc1-ru.png" alt="Russian home screen in light mode"></a></td>
    <td width="50%"><a href="screenshots/rc1-en.png"><img src="screenshots/rc1-en.png" alt="English home screen in dark mode"></a></td>
  </tr>
  <tr>
    <td align="center">Light · Russian</td>
    <td align="center">Dark · English</td>
  </tr>
</table>

<sub>Screenshots from RC1. Button labels and the connection sequence changed in 1.0.0.</sub>

## What the status means

| Panel | What to look for |
| --- | --- |
| Engine | ALT12 is the default. Settings also lets you check direct access first. Experimental ByeDPI is manual. |
| Services | YouTube website and metadata checks are separate from Discord API and Gateway checks. Playback and voice need their own tests. |
| Network | Profiles are stored locally. HTTPS response time measures a web request, not game or voice latency. |

<details>
<summary><strong>What was tested in 1.0.0?</strong></summary>

The user confirmed ALT12 startup, YouTube playback, Discord use and network restoration after disconnect on another PC without a VPN. Playback duration and decoded frames were not measured. Separate Discord API and Gateway logs come from Auto 1. No separate Discord Voice measurement is available for 1.0.0. Results vary by network.

</details>

<details>
<summary><strong>Manual updates, profiles and rollback</strong></summary>

Automatic app updates are disabled. Exit from the tray, keep the previous version and back up the profile before extracting a new version into a separate folder. To roll back, close the new version and restore the previous folder and its matching profile.

- Profile for 1.0.0 — `%LOCALAPPDATA%\StepErrrr\FlowDPI-100`
- Shared engine cache — `%LOCALAPPDATA%\StepErrrr\FlowDPI\engines\Flowseal\2.0.0`

Diagnostics contact external services. [Installation and recovery](INSTALL.md) · [Troubleshooting](TROUBLESHOOTING.md)

</details>

## Source and licensing

[Build instructions](BUILD.md) · [Contributing](CONTRIBUTING.md) · [Third-party notices](THIRD_PARTY_NOTICES.md) · [Copyright](COPYRIGHT) · [Branding](TRADEMARK.md)

The [StepErrrr Source Available License 1.1](LICENSE) permits free personal use, study and private modifications. Commercial use and distribution of copies or derivative builds require [written permission](COMMERCIAL.md), subject to section 4. Third-party licenses remain in effect.

Maintained by **StepErrrr** with assistance from OpenAI Codex. The app icon was drawn with System.Drawing using Codex-generated code. No exclusive rights in AI output are asserted.

**Contact** · [step.errrr.contact@proton.me](mailto:step.errrr.contact@proton.me) for questions, licensing and private security reports.
