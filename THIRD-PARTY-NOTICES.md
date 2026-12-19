# Third-party notices

CleanDroid is free software by CJR Labs, licensed under the GNU General Public License v3.0 (`LICENSE.txt` next to
the application). Source code: https://github.com/cjrlabs/cleandroid-oss. It includes the third-party components
listed below. Each one remains under its own license; the full license texts are in the `licenses` folder next to the
application.

## 1. Android SDK Platform-Tools (adb)

Shipped unmodified in the `platform-tools` folder next to `CleanDroid.exe` and started as a separate program.

| Component | Files | Version | License | Source |
|---|---|---|---|---|
| Android SDK Platform-Tools | adb.exe, AdbWinApi.dll, AdbWinUsbApi.dll | 37.0.3 | Apache-2.0 and others, see `platform-tools\NOTICE.txt` | https://developer.android.com/tools/releases/platform-tools, source: https://android.googlesource.com/platform/packages/modules/adb |

Downloaded from Google (`dl.google.com`) by `build/fetch-adb.ps1` at a pinned version and SHA-256. Google's own
notice file (`NOTICE.txt`) ships next to adb and lists every component inside it.

## 2. Compiled into CleanDroid.exe (.NET / NuGet)

The application is compiled with .NET Native AOT, so the following libraries are part of the executable.

| Component | Version | License | License text |
|---|---|---|---|
| .NET runtime and libraries (incl. Microsoft.Extensions.*, System.Diagnostics.EventLog) | 10.0 | MIT | dotnet-runtime.txt, dotnet-runtime-THIRD-PARTY-NOTICES.txt |
| Avalonia (Avalonia, .Desktop, .Win32, .Skia, .HarfBuzz, .Themes.Fluent, .Fonts.Inter, …) | 12.1.6 | MIT | Avalonia.txt |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | CommunityToolkit.txt |
| SkiaSharp | 3.119.4 | MIT | SkiaSharp.txt |
| HarfBuzzSharp | 8.3.1.3 | MIT | HarfBuzzSharp.txt |
| MicroCom.Runtime | 0.11.6 | MIT | MicroCom.txt |
| Tmds.DBus.Protocol | 0.94.1 | MIT | Tmds.DBus.txt |
| Serilog, Serilog.Extensions.Hosting/Logging, Serilog.Sinks.Console/File | 4.4.0 / 10.0.0 / 6.1.1 / 7.0.0 | Apache-2.0 | Apache-2.0.txt |
| Velopack (installer and updates) | 1.2.161 | MIT | Velopack.txt |

## 3. Native graphics libraries (from NuGet)

| Component | Files | License | License text |
|---|---|---|---|
| Skia (via SkiaSharp) | libSkiaSharp.dll | BSD-3-Clause and others | Skia-HarfBuzz-native-THIRD-PARTY-NOTICES.txt |
| HarfBuzz (via HarfBuzzSharp) | libHarfBuzzSharp.dll | MIT ("Old MIT") and others | Skia-HarfBuzz-native-THIRD-PARTY-NOTICES.txt |
| ANGLE (via Avalonia.Angle.Windows.Natives) | av_libglesv2.dll | BSD-3-Clause | ANGLE.txt |

## 4. Font

| Component | Used for | License | License text |
|---|---|---|---|
| Inter (via Avalonia.Fonts.Inter) | user interface font | SIL Open Font License 1.1 | Inter-OFL-1.1.txt |

Android is a trademark of Google LLC. CleanDroid is not affiliated with Google LLC or any device manufacturer named
in the app.
