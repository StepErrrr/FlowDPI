# FlowDPI 1.0.0 Portable Preview
StepErrrr · Windows 10 version 1809 or later / Windows 11 · x64 · [Русский](README-RU.md)

FlowDPI checks direct access to Discord and YouTube, shows each service separately and stores network profiles locally. Portable only. Online updates are disabled.

[Install and recover](INSTALL.md) · [Troubleshooting](TROUBLESHOOTING.md) · [Security](SECURITY.md) · [Contributing](CONTRIBUTING.md)

For review only. The proposed Source Available terms await the author's approval. See LICENSE and COPYRIGHT. This package has no Authenticode publisher signature. Windows may warn or block startup. Do not bypass security warnings.

## First launch

1. Compare the ZIP's SHA-256 against a trusted copy of SHA256SUMS.txt. Extract the entire folder to a new local directory. Keep earlier versions separate. No installer, SDK or separate .NET runtime is required.
2. Run START.cmd or open FlowDPI/FlowDPI.exe as a regular user. Choose Smart and press Start. The app checks direct access first. It does not change your VPN settings.
3. For ALT12, download **Source code (zip)** from [Flowseal 2.0.0](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0). In Settings select Import ZIP once, without unpacking or renaming the original. The verified archive is retained in the Windows user profile. Flowseal is not bundled.
4. Launch ALT12 only if you accept the Windows elevation prompt and the possible effect of WinDivert on traffic from other programs. Stop through the app or tray. If another filter is active, exit its owner normally. Never remove an unfamiliar driver or turn off protections. A VPN or proxy may prevent activation.

Discord web access does not verify voice. YouTube metadata does not establish playback. HTTPS timings do not measure gaming latency. Results vary by network. Experimental ByeDPI is manual under Advanced settings.

## Manual updates and recovery

Online updates are disabled. Exit from the tray, save the previous version and back up the entire closed profile directory. Extract each new build into a separate empty folder. Never install over a working copy. To recover, close the new build and use the previous folder with its original database.

Portable still writes local data. This preview uses %LOCALAPPDATA%\StepErrrr\FlowDPI-100-PortableReview. The separate engine archive is shared under %LOCALAPPDATA%\StepErrrr\FlowDPI\engines\Flowseal\2.0.0. Diagnostics contact public services. See SECURITY.md and THIRD_PARTY_NOTICES.md.

## Terms and contact

[License 1.1 draft](LICENSE) · [Copyright](COPYRIGHT) · [Commercial requests](COMMERCIAL.md) · [Branding](TRADEMARK.md) · [Third-party notices](THIRD_PARTY_NOTICES.md)

The proposal permits free personal use, study and private modifications. Commercial use and distribution of derivative builds require written permission, subject to section 4. The draft has no effect before author approval.

For general inquiries, permission requests and private vulnerability reports, contact StepErrrr at [step.errrr.contact@proton.me](mailto:step.errrr.contact@proton.me).
