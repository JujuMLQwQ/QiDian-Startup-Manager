# QiDian Startup Manager

> [简体中文](README.md) · **English** · [日本語](README.ja.md) · [한국어](README.ko.md) · [Русский](README.ru.md) · [繁體中文](README.zh-TW.md) · [Deutsch](README.de.md)

A single place to manage everything Windows starts automatically. Windows scatters startup locations across the registry Run keys, Startup folders, Task Scheduler logon/boot triggers, and services set to start at boot. QiDian pulls all of them into one list, and adds a **fifth kind of startup: Hosted Startup** — a QiDian-owned daemon that launches your programs in the delay order you choose.

> Version 1.26.1 · Single-file exe · No third-party dependencies · Windows 7 SP1 / 8 / 8.1 / 10 / 11 · Built-in 简体中文 / 繁體中文 / English / 日本語 / 한국어 / Русский / Deutsch

[![Release](https://img.shields.io/github/v/release/JujuMLQwQ/QiDian-Startup-Manager?color=7C5CFF&label=release)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/JujuMLQwQ/QiDian-Startup-Manager/total?color=3BA55D&label=downloads)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases)
[![Stars](https://img.shields.io/github/stars/JujuMLQwQ/QiDian-Startup-Manager?color=F5A524&label=stars)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/stargazers)
[![Build](https://img.shields.io/github/actions/workflow/status/JujuMLQwQ/QiDian-Startup-Manager/build.yml?branch=main&label=build)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/actions/workflows/build.yml)
[![License](https://img.shields.io/badge/license-MIT-2F81F7)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%207%20%E2%86%92%2011-0078D4)](docs/%E5%85%BC%E5%AE%B9%E6%80%A7%E8%AF%B4%E6%98%8E.md)

<a href="https://github.com/JujuMLQwQ/QiDian-Startup-Manager">
  <img src="docs/card.svg" alt="启点 · 启动管理器 QiDian Startup Manager" width="830"/>
</a>

![Main window (dark · Simplified Chinese)](_probe/page_list.png)

![Settings page (embedded page)](_probe/page_settings.png)

![About page](_probe/page_about.png)

![Operation log (terminal style)](_probe/page_log.png)

![Main window (English)](_probe/en/page_list.png)

## Five kinds of startup

| Kind | Coverage | Notes |
| --- | --- | --- |
| Registry | HKCU / HKLM Run and RunOnce, HKLM Wow6432Node Run/RunOnce, and Policies\Explorer\Run | What most installers use by default |
| Startup folders | Per-user and common Startup folders | Resolves .lnk targets and arguments; .url reads the URL |
| Task Scheduler | Logon triggers, boot triggers | Definitions read through schtasks /query /xml |
| Services | Windows services in the HKLM services key (auto-start only by default, toggle to show all) | Read-only full picture (run state / PID / host / dependencies / description / triggers); per-item startup type and delayed-auto-start switching, plus start/stop of the running instance; critical services are locked, nothing is deleted, no bulk operations |
| Hosted Startup | QiDian's hosted.json plus the --daemon process | Independent delay per program, optionally waiting for CPU to settle or free memory before launching, so boot does not fight for resources |

## Actually managing, not just adding

- **Enable / Disable**: an inline toggle. Disabling is not deletion — registry values are serialized wholesale into HKCU\Software\QiDian\Quarantine, and files in Startup folders are moved to a quarantine directory with their metadata preserved, ready to be restored exactly as they were.
- **Edit**: name, command line, working directory, delay, run as administrator, trigger (logon/boot) are all editable; hosted items are edited straight in the hosted list.
- **Delete**: registry values, shortcuts, and scheduled tasks are each deleted according to their own semantics; the confirmation before deletion can be turned off.
- **Run now**, **Open file location**, **Copy command line**, **View details** (publisher, digital signature status, file size, modification time, risk score and its reasons).
- **Search and filter**: full-text search + source filter (five kinds) + status filter (disabled / risky / missing file / duplicate) + statistics cards; entries pointing at the same program get a duplicate badge.
- **Risk hints**: a missing file is high risk, a file in a temp/download directory is medium risk, an unsigned executable is low risk.
- **Tray resident**: closing the window and minimizing can each send it to the tray; the tray menu follows the theme (custom rounded menu since v1.3.4) and can toggle autorun and residence in one click.
- **Log and backups**: qidian.log records every write and delete; the backup and quarantine directories can be opened at any time; the "Startup snapshots" card in settings saves a full list of the four source types in one click, and restoring takes another automatic backup plus a second confirmation listing what will be deleted / restored (services are not included).

## Interface

A custom-drawn borderless WPF window with light/dark themes switched at runtime (no restart): custom title bar, sidebar source/status filters, six statistics cards, filter chips, inline status chips and an icon column. Icons are extracted from the target exe; signatures are verified with WinVerifyTrust. Settings, editing, and detail dialogs share the same palette as the main window, so dark mode never flashes white.

## Updates

Current **v1.26.2**: After an update downloads, extracts and validates, it now waits for the user instead of restarting automatically. The primary button and title-bar badge say Restart update and explain that the new version takes effect after restarting; until the user clicks, no apply script is delivered, the app does not quit and LastUpdated is unchanged. Restart later clears the partial package and returns to idle. Clicking Restart update first passes the existing CanUpgrade version gate, then Apply → LooksValid → one LastUpdated write → a 3-second timer → exit; the existing apply.bat replaces and relaunches the new version. AutoUpdater and UpdateChecker are untouched. The close dialog gets a rounded custom-drawn checkbox with the same rounded keyboard focus outline, Theme.* colors and a compact layout only for that dialog; other dialogs and the three choices are unchanged. Every visible version uses v{Version} · installed / portable. Ten new Chinese strings are genuinely translated into all seven languages with German before A(). The new updconfirm suite covers five scenarios plus a guard negative control; builds, self-tests, 7-language 40-page grey boxes, existing suites, both form factors, installer, audit, red lines and final reconciliation are green. Nothing was deleted; the real installation and official uninstall key were untouched. Jointly by DeepSeek + WorkBuddy.

Previous **v1.26.1**: The check interval grows from 6/12/24 to six options 6/12/24/168/720/4320 hours, adding Weekly / Monthly / Every six months, genuinely translated into all seven languages as frequency terms (not durations such as one week or one month). The 4320-hour interval is clamped before it reaches the timer Interval so no ArgumentOutOfRangeException is thrown, and the status bar shows a friendly name instead of "4320 hours". Closing the window now opens a built-in dialog with three choices (Exit completely / Keep in tray / Cancel); checking "Remember my choice" persists CloseAction as 1 or 2 so later closes act immediately without another dialog. The dialog has ShowInTaskbar=false, no DragMove on its header, an Owner, ResizeMode=NoResize and no border; new UI strings are genuinely translated into all seven languages. The auto-update mechanism is untouched this round; nothing was deleted and the real installation was not modified. Jointly by DeepSeek + WorkBuddy.

Earlier **v1.26.0**: Root-causes the stale-conclusion false alarm — after upgrading to v1.25.9 the app still showed "New version v1.25.8 found" and "Current version v1.25.9 · can auto-upgrade", and Update could download the older package over the running executable. A startup reconciliation plus six defence layers tie both the display and the download gate to "a genuinely newer version exists on GitHub"; the stale-conclusion scenario now produces **zero server requests and zero files written under `updates/`**, and a FAILED receipt is announced only when the conclusion changes. Update disables the button immediately and walks through Preparing / Checking / Downloading N% / Restarting / Retry, driven by a presentation-layer `_updStage` and a 10-argument `Derive` overload (the eight-state machine is untouched), so there is no more "clicked, nothing happened, failure a moment later". When a newer release is found, its GitHub Release name and notes are fetched and shown in a "Release notes" card on the settings page, sanitised in six steps within the 80/360/6/120 character limits; when there is no update the UI stays unchanged. Release body text is third-party content and is deliberately not translated, while the 6 new UI strings are genuinely translated into all seven languages. Installer: read-only `--dump`, `--silent` downgrade guard, in-place upgrade, first launch after upgrade and uninstall — 68/68. Three new isolated suites: `updgate` 221 assertions, `updflow` across seven languages, `updnotes` 168 assertions; all builds, self-tests, seven-language 40-page grey boxes, both form factors and red-line checks are green.

Earlier **v1.25.9**:Fixed a serious auto-update bug: on launches that skip the online check and restore only the last result, the asset list was lost, so Update now always reported "No portable asset for this release yet". The result and the Release asset list are now persisted together with a whitelist (only this repository's Release URLs and loopback probe URLs); a missing list triggers one refresh, and a refresh that finds no newer release never downloads an older package over itself. Rounded buttons, navigation items, chips and dialog buttons no longer show the default square dashed focus rectangle: keyboard focus is drawn as an accent outline on the same rounded border. Added the missing seven-language translation for "Download failed, cannot reach the server" and corrected the misleading FAILED receipt message. New updassets probe: 10/17 FAIL before the fix vs 27/0 after, 189/189 across seven languages, 7/7 on the lazy-refresh path and 33/33 in an isolated end-to-end delivery (real download, extract, replace, OK receipt); all builds, self-tests, seven-language probes, 40-page grey boxes and both form factors are green.

Earlier **v1.25.8**: **minimum window width raised to 1360 DIP** (height stays 860; six constants share one source and the actual size is clamped back to the work area on small screens), **ten re-layered brushes in the light theme** (cards, borders and muted text no longer blend into the white background; CardHover/Bg goes from 1.011 to 1.087, TextMuted/Card from 2.544 to 4.587), **a single click anywhere on a list card opens the details page** (the chevron stays; modifier keys, multi-selection, row buttons and the status pill are excluded, a double click opens details once, hover shows a hand cursor), **padding-only fix for input boxes** (usable content height goes from 18 to 28/26 DIP, so mixed seven-language strings, Chinese input and 200+ character pastes are no longer clipped vertically; height, corner radius and border unchanged), and **three German about-page translations hardened by ordering** (`_de` written before the matching `A()`); all three builds, self-tests, seven-language traymenu 140/140 and updstate 336/336, the new cardclick / fieldvp probes, 40-page grey boxes and both form factors are green; `src/app.manifest`, the `-r` reference set and six `-resource:` entries are byte-for-byte unchanged.

> This release ran all three layers of self-checks — black-box (real rendering / isolated install, upgrade, repair, uninstall / seven-language probe), white-box (pure-function self-test), and gray-box (real window geometry measurements + multi-page wizard screenshots) — and compared against a source snapshot taken before the changes. See [CHANGELOG.md](CHANGELOG.md).

> The tray icon is promoted automatically (QiDian writes its own path's `IsPromoted=1` and re-registers), so you never need to open Windows' "Other system tray icons" switch; moving the extracted folder is handled the same way.

| Version | Main changes |
| --- | --- |
| v1.26.2 | Updates wait for user confirmation after download; rounded custom close-dialog checkbox and compact layout; every visible version shows installed / portable form; new updconfirm suite; seven-language translations and full regression green |
| v1.26.1 | Six check intervals (6/12/24/168/720/4320 h, adding Weekly / Monthly / Every six months) with genuine seven-language translations, 4320 h timer clamp and a friendly status name; built-in close dialog with three choices plus remembered CloseAction (1/2), no taskbar entry / no dragging / Owner / NoResize / borderless; new closeask and updint suites with guard negative controls; auto-update untouched, builds / self-tests / 7-language 40-page grey boxes / both form factors / installer / red lines all green |
| v1.26.0 | Stale-conclusion false alarm and downgrade overwrite rooted out by six defence layers (0 server requests, zero files under updates/); instant transition states on click; GitHub Release notes card with 80/360/6/120 sanitising; installer 68/68; updgate 221 / updflow 7 languages / updnotes 168; builds / self-tests / 7-language 40-page grey boxes / both form factors all green |
| v1.25.9 | Auto-update restore-state asset loss fixed with a whitelist and one refresh (no downgrade overwrite); rounded-focus outlines for 8 styles and dialog buttons; 2 genuine translations plus corrected FAILED text; updassets 189/189 across seven languages, lazy 7/7, isolated delivery 33/33; builds / self-tests / probes / grey boxes / dual form all green |
| v1.25.8 | 1360 min width from six shared constants plus work-area clamp; ten re-layered light brushes; whole-card click into details; padding-only input fix behind a real reproduction gate; German ordering hardening; builds / self-tests / 7-language probes / cardclick / fieldvp / grey boxes / dual form all green |

For earlier versions see [CHANGELOG.md](CHANGELOG.md).

## Two package forms

### Portable (unzip and run)

Unzip 启点启动管理器-便携版.zip and double-click 启点启动管理器.exe. The QiDian.portable file beside it is the portable marker: both the installed and portable forms keep all data (settings, hosted list, backups, quarantine, icon cache, upgrade temp files) in QiDianData\ next to the exe, so copying the folder carries the entire state with it.

### Installer

Run 启点启动管理器-安装版.exe: an installer carrying the main program payload. You can choose the install location, whether to create desktop/Start Menu shortcuts, and whether to launch the hosted daemon at boot. It installs into the current user's directory and normally needs no administrator rights; uninstall information goes to HKCU's Uninstall\QiDianStartupManager, so it can be removed from "Apps & features" or by running 卸载.exe in the install directory.

Command line: --silent --dir=PATH, --uninstall, --no-shortcuts.

## Building

No Visual Studio, no MSBuild, no network needed: the Roslyn compiler builds directly against the .NET Framework 4.x reference assemblies.

```bash
bash build.sh build/启点启动管理器.exe          # 主程序
bash build_installer.sh                        # 主程序 + 安装版（自动内嵌载荷）
```

Self-check: `启点启动管理器.exe --selftest` really creates / disables / enables / deletes four kinds of test entries and writes selftest.log.

## Compatibility

| System | Status | Notes |
| --- | --- | --- |
| Windows 11 / 10 | Full support | Light/dark themes, Task Scheduler read/write, highestAvailable by default; no manual elevation needed under an administrator account |
| Windows 8.1 / 8 | Full support | Same as above, no system-level differences |
| Windows 7 SP1 | Supported | Requires .NET Framework 4.x (included in normal Windows Update rollups; the built-in 3.5.1 is not enough) |

Details in docs/兼容性说明.md.

## Layout

```
src/Core/     Scanning and management: registry, Startup folders, Task Scheduler, Hosted Startup, enumeration/icons/signatures, JSON, settings
src/UI/       WPF interface: MainWindow.xaml (loaded at runtime with XamlReader), Shell controller, dialogs, themes
src/Tools/    Self-test cases
src/Setup/    Installer (custom-drawn WinForms, main program embedded)
_probe/       Development probes and rendered screenshots
```

## Support the project

If QiDian saved you time wrestling with startup entries, scan to leave a tip. Any amount is welcome, and the project stays free and open source.

<img src="_assets/reward.png" alt="赞赏二维码" width="360"/>

The same QR code is built into the app's "About → Project info" page.

## License

MIT License, full text in [LICENSE](LICENSE). Free to use, modify, and distribute, including commercially, as long as the copyright notice and license text are retained.

**Design and implementation**: DeepSeek (Little Code Sauce) · WorkBuddy · **Testing and acceptance**: JujuMLQwQ

> Up to v1.13.1 developed by DeepSeek alone; from v1.14.0 jointly by DeepSeek and WorkBuddy, with JujuMLQwQ on testing and acceptance.

Project home: [GitHub](https://github.com/JujuMLQwQ) · jujuawa@qq.com · [Bilibili](https://space.bilibili.com/1756877573)

## Star history

[![Star History Chart](https://api.star-history.com/svg?repos=JujuMLQwQ/QiDian-Startup-Manager&type=Date&theme=dark)](https://star-history.com/#JujuMLQwQ/QiDian-Startup-Manager&Date)

Chart drawn daily by [star-history.com](https://star-history.com); if it is slow or fails to load, click the chart for the interactive version.
