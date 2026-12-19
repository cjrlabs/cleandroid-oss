# CleanDroid

> Remove bloatware from Android phones on Windows. No root needed.

**[cleandroid.de](https://cleandroid.de)** has the overview, screenshots and FAQ.

CleanDroid is a free Windows app that removes preinstalled apps from Android devices over adb. Pick one of the
ready-made lists or choose the packages yourself. Every package the app knows has a plain-language note, and anything
that could break the phone is marked as such.

[![Latest release](https://img.shields.io/github/v/release/cjrlabs/cleandroid-oss?label=release&color=0066cc)](https://github.com/cjrlabs/cleandroid-oss/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/cjrlabs/cleandroid-oss/total?color=0066cc)](https://github.com/cjrlabs/cleandroid-oss/releases)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20(x64)-0078d4)](https://github.com/cjrlabs/cleandroid-oss/releases/latest)
[![License: GPL-3.0](https://img.shields.io/badge/license-GPL--3.0-blue)](LICENSE)

![CleanDroid showing the EasyDebloat page with the Google bloatware list](docs/screenshot.webp)

## What it does

- **EasyDebloat:** ready-made lists for Google apps, Android system bloat, third-party apps and the apps of each
  manufacturer (Google, Huawei, OnePlus, Oppo, Realme, Samsung, Vivo, Xiaomi). Recommended packages are preselected,
  optional ones you tick yourself. Risky packages are never part of a list.
- **ProDebloat:** every installed package, with a filter. Known packages show their name and note; risky ones are
  flagged and named again in the confirmation.
- **Restore:** lists the apps that were removed or disabled on the device and brings them back.
- **Devices:** detected automatically, with hints when USB debugging isn't allowed yet.

Nothing is removed without a confirmation. Apps are removed for the current user (`pm uninstall --user 0`); the APKs
stay on the system partition, so Restore or a factory reset brings them back. On Android 17 and newer, system apps
can't be uninstalled for a user without root any more; CleanDroid then disables them instead and says so.

The app is in English and German.

## Install

Download `Setup.exe` from the [latest release](https://github.com/cjrlabs/cleandroid-oss/releases/latest) and run it.
No admin rights needed, and adb is included. A portable ZIP is attached to every release as well.

> The app isn't code-signed, so Windows SmartScreen may warn the first time. Choose **More info → Run anyway**.
> Every release is checked on VirusTotal before it goes up.

On the phone, turn on the developer options and **USB debugging** (the Help page in the app shows how), connect it
with a USB cable and allow the computer when the phone asks. Some phones need the manufacturer's USB driver on Windows.

**Updates:** the installed app checks this repository's releases at start and asks before it downloads anything. An
update is only installed if its feed carries our signature, so a fork or a hijacked account can't push one.
**Betas** are published as pre-releases here; watch or star the repository to see them. The app never switches to a
beta on its own.

Requires Windows 10 or 11 (x64).

## How it works

| Part | What it does |
|---|---|
| [Android SDK Platform-Tools](https://developer.android.com/tools/releases/platform-tools) | `adb.exe` from Google, pinned to one version and verified by SHA-256 at build time. Runs as a separate process; the app stops its adb server when it exits. |
| `src/CleanDroid.Core/Debloat/catalog.json` | The package catalog: name, risk (`recommended`, `optional`, `risky`) and an English and German note for every known package, plus the EasyDebloat lists. Tests check its rules. |
| [Velopack](https://github.com/velopack/velopack) | Installer and updates from this repository's GitHub releases, with our own ECDSA signature on the feed. |

## Build from source

Requires Windows x64 and the .NET SDK 10 or newer.

```bash
dotnet build CleanDroid.slnx                          # build everything
dotnet run --project src/CleanDroid.App               # start the app
dotnet test --solution CleanDroid.slnx                # tests
dotnet publish src/CleanDroid.App -c Release -r win-x64 -o artifacts/publish   # Native AOT
```

- The first build downloads the pinned platform-tools from Google into `native/platform-tools`
  (`build/fetch-adb.ps1`, pin in `build/platform-tools.json`, SHA-256 verified).
- The Native AOT publish needs Visual Studio with **Desktop development with C++**.
- Your own builds don't update themselves; updates need the signature of the official releases.

## Caveats

- **Know what you remove.** The lists are conservative, but every phone is different. If something stops working,
  bring the app back under Restore.
- **Updates and factory resets** can bring removed apps back. Run the list again afterwards.
- **Windows only.** No macOS, Linux or ARM build is planned.

## Privacy

**Your device data stays on your PC.** No account, no ads, no telemetry. The only internet connection the app makes
is the update check (GitHub). Everything else goes over USB to your phone.

## Contributing

Issues are welcome: bugs, phones that behave oddly, packages that are missing from the catalog or are rated wrong.
CleanDroid is developed in a private repository; every release lands here as one commit with the complete source,
tagged with its version. Pull requests are welcome too. They are applied by hand and show up with the next release,
credited to you.

| Where to start | Role |
|---|---|
| `src/CleanDroid.App` | Avalonia UI: views, view models (MVVM, compiled bindings only), styles, strings, updater |
| `src/CleanDroid.Core` | adb client and output parsing, package catalog, debloat runner (no UI) |
| `tests/` | xUnit tests |

Ground rules: the code stays Native AOT clean (no reflection-based libraries, `System.Text.Json` with source
generation only), every package name is validated before it reaches `adb shell`, and warnings are errors.

### Package catalog

A new package needs a name, a risk and a note in English and German. `recommended` means safe to remove for almost
everyone, `optional` depends on the user, `risky` can break the phone (never in an EasyDebloat list). Manufacturer
lists only hold that brand's apps. Please say which phone and Android version you tested on.

### Translations

Every visible string lives in `src/CleanDroid.App/Resources/Strings.resx` (English) and `Strings.de.resx` (German). A
new string goes into both. A new language is a new `Strings.<code>.resx` plus an entry in the language list in
Settings.

### Device output

Logs must not contain serial numbers, IMEIs or account names. Replace them before you attach output to an issue or a
pull request.

## License

[GNU General Public License v3.0](LICENSE). Copyright © 2025-2026 CJR Labs.

Third-party components keep their own licenses: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and
[licenses/](licenses/). Android is a trademark of Google LLC. CleanDroid is not affiliated with Google or any device
manufacturer.

## Credits

Built by [CJR Labs](https://cjrlabs.com), on the shoulders of
[Android SDK Platform-Tools](https://developer.android.com/tools/releases/platform-tools),
[Avalonia](https://avaloniaui.net),
[Velopack](https://github.com/velopack/velopack),
[CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet),
[Serilog](https://serilog.net) and the [Inter](https://rsms.me/inter/) typeface.
