# PCL.Avalonia

English | [简体中文](README.zh-CN.md)

A third-party cross-platform port of [Plain Craft Launcher 2](https://github.com/Meloong-Git/PCL) (based on PCL 2.14), built with **Avalonia 12.1.4 + .NET 10**. The UI and business logic are implemented in VB.NET. Windows and Linux (Wayland / X11) are fully supported, macOS builds are experimental, and BSD is source-level experimental support.

- Current version: this branch (`main`) is **Stable 14.3.1**; snapshot builds live on `dev` ([Releases](https://github.com/SuyihQwQ/PCL.Avalonia/releases))
- This is an **independent third-party port**, not an official PCL release and not affiliated with Mojang or Microsoft.

## Features

- Install, launch and isolate vanilla Minecraft and mod loaders (Forge / NeoForge / Fabric / Quilt / OptiFine, etc.)
- Modpack installation (drop `zip` / `mrpack` files), instance import/export
- Mods, resource packs, shaders and datapacks from Modrinth and CurseForge (MCIM mirror when no API key is available)
- Offline, Authlib-Injector, Nide and Microsoft login; skin management
- Automatic Java detection and download (Azul Zulu), memory and JVM argument configuration
- Network proxy (system / SOCKS5 / HTTP), bundled fonts, music player, themes and Chinese/English UI
- Toolbox: system information card (fastfetch style), launch script export, Windows memory cleanup

## Clone and build

```bash
# The submodule (MeloongCore.Avalonia) must be cloned as well
git clone --recursive https://github.com/SuyihQwQ/PCL.Avalonia.git
cd PCL.Avalonia

# If you cloned without --recursive:
git submodule update --init --recursive

# Build and run
dotnet build PCL.sln
dotnet run --project PCL/PCL.vbproj
```

- Requires the **.NET 10 SDK**; Linux needs a Wayland or X11 desktop, macOS uses the native backend
- See "Platform notes" below for macOS / BSD build and runtime details
- After changing an `x:Name` in `.axaml`, run `python3 tools/XamlGen/gen_fields.py` (Python 3 required)
- Tests: `dotnet test PCL.Tests/PCL.Tests.csproj` (xunit.v3 + Avalonia.Headless, no display server needed, 353 cases)

## Publish self-contained builds

Release builds must inject the launcher notice source and the CurseForge API key through environment variables (both are written to `obj/` only and never committed):

```bash
export PCL_NOTICE_URL="https://<your-notice-host>/notice.json"
export PCL_CURSEFORGE_API_KEY="<your CurseForge key>"
```

```bash
# Linux (executable: pcl-avalonia)
dotnet publish PCL/PCL.vbproj -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -o dist/package/linux-x64

# Windows (can be cross-published from Linux; produces PCL.Avalonia.exe)
dotnet publish PCL/PCL.vbproj -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:EnableWindowsTargeting=true \
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
  -o dist/package/win-x64

# macOS (Apple Silicon / Intel; can be cross-published; the output is a plain executable, no .app bundle yet)
dotnet publish PCL/PCL.vbproj -c Release -r osx-arm64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -o dist/package/osx-arm64

dotnet publish PCL/PCL.vbproj -c Release -r osx-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -o dist/package/osx-x64
```

Release binaries are GPG-signed: `sha256sum -c SHA256SUMS && gpg --verify SHA256SUMS.asc SHA256SUMS`; public key: `PCL.Avalonia-signing-key.asc`.

## Branches and credentials

- `main`: stable. The Microsoft OAuth Client ID is included in the source; the CurseForge API key is injected at build time via `PCL_CURSEFORGE_API_KEY` and never committed.
- `dev`: snapshot builds. Client ID and the optional CurseForge key are read from `PCL_MS_CLIENT_ID` and `PCL_CURSEFORGE_API_KEY`.

Without a CurseForge key, CurseForge requests use the MCIM mirror (`mod.mcimirror.top`).

## Project layout

| Path | Description |
| --- | --- |
| `PCL/` | Launcher application (Avalonia UI and business logic) |
| `PCL/Controls/` | Custom controls (`MyButton`, `MyListItem`, `MyCard`, etc.) |
| `PCL/Modules/` | Launching, downloads, Java, resource search, proxy, animation, localization |
| `PCL/Pages/` | Page views and code-behind |
| `PCL/Assets/` | Images, bundled fonts and language packs |
| `PCL/Generated/` | Control fields generated from XAML (do not edit manually) |
| `PCLCS/` | Minecraft version JSON, launch arguments and Java compatibility |
| `PCL.Compat/` | Avalonia / platform compatibility layer |
| `MeloongCore.Avalonia/` | Shared infrastructure (git submodule, project-specific fork) |
| `PCL.Tests/` | Headless regression tests |
| `tools/XamlGen/` | Generates `PCL/Generated/*.g.vb` |
| `reference/` | Original PCL sources for reference (read-only, ignored by git) |

## Configuration and data

The launcher no longer writes data next to the executable (macOS `.app` bundles, AppImages and `/usr/bin` are often read-only). Data lives in the user's home directory:

- Data folder: `~/PCL.Avalonia/` (`%USERPROFILE%\PCL.Avalonia\` on Windows)
- Default Minecraft folder: `~/.minecraft/` (`%USERPROFILE%\.minecraft\` on Windows)
- Settings: `~/PCL.Avalonia/Registry.ini` on non-Windows, `HKCU\Software\PCL.Avalonia` on Windows
- Temporary files: `PCL/` under the system temp directory

The data folder has three modes, recorded in a shared `PathConfig.ini` (under `%APPDATA%\PCL.Avalonia\` on Windows, `~/.config/PCL.Avalonia/` elsewhere) keyed by the full executable path:

| Mode | Data folder |
| --- | --- |
| System | `~/PCL.Avalonia/` (`%USERPROFILE%\PCL.Avalonia\` on Windows) |
| Portable | `PCL.Avalonia/` next to the program (parent of the `.app` on macOS) |
| Custom | a folder of your choice |

On first run without an entry: if a `PCL.Avalonia/` folder already exists next to the program, portable mode is used; otherwise the launcher asks whether to use system or portable mode. Change it in Settings → System → Data folder (restart required). An unwritable target falls back to system mode with a log entry.

Account settings (the part upstream stores in the registry) live in the shared `Registry.ini`, so **all instances share one login**; UI preferences follow each data folder.

The UI language follows the system language by default; Simplified Chinese and English are available. All builds work with offline, Nide, Authlib-Injector and Yggdrasil Connect accounts; non-Microsoft accounts only see the same optional "buy the game" reminder as upstream PCL.

## Platform notes

### Windows

- Uses the fixed Totoro Blue theme per the PCL Repository Reasonable Use Guide; theme customization is disabled
- Windows-only features are enabled: memory optimization, Java Launch Wrapper and system GPU preference
- Toolbox → Utilities → Clean memory empties every process working set and the system file cache; without admin rights it relaunches itself elevated (same as upstream) and reports how much was freed
- If writing the GPU preference fails, it also retries elevated and only warns when that fails too

### Linux

- Follows the GTK / KDE / GSettings system cursor theme
- Client-side decorations on Wayland; instance folders watched through a separate window listener on X11
- File drag-and-drop uses the `Copy` effect (Avalonia Wayland backend limitation)
- Installs a generated `PCL.Avalonia.desktop` entry
- System proxy is read from environment variables, KDE `kioslaverc` and GNOME `gsettings`
- GPU preference is applied through PRIME environment variables

### macOS (experimental)

- Settings live in `~/Library/Application Support/PCL.Avalonia/` (other platforms use `<program folder>/PCL.Avalonia/` plus XDG config directories)
- Uses the Avalonia native backend; startup errors are shown through `osascript`
- Java search includes `/Library/Java/JavaVirtualMachines`, `~/Library/Java/JavaVirtualMachines` and Homebrew / MacPorts JDKs
- Azul Zulu download is supported; system information is read via `sysctl` / `system_profiler`
- Game windows are detected through the CoreGraphics window list (only owner PID and layer are read, so no Screen Recording permission is needed); ancient versions that print no log are detected as soon as their window appears
- No `.app`/dmg packaging yet; run the executable directly
- Windows-only memory optimization, Java Launch Wrapper and GPU preference settings are disabled

### BSD (experimental, source-level only)

- FreeBSD / OpenBSD / NetBSD / DragonFly are recognized: XDG config directories and `sysctl`-based system information
- Uses the Avalonia X11 backend explicitly (X11 and Skia dependencies required)
- Java search includes `/usr/local/openjdk*`, `/usr/local/*jdk*`, `/usr/local/share/java`, `/usr/pkg/java`, etc.; Azul Zulu has no BSD builds, so automatic download is skipped
- Minecraft rules reuse the `linux` branch
- Windows-only features stay disabled; .NET and Avalonia do not ship BSD runtime packs on NuGet, so there are no official binaries — self-build on BSD with a community .NET runtime

## Future plans

1. Complete macOS support (`.app`/dmg packaging and system integration)
2. Rewrite the VB.NET part in C#
3. ConnectX-powered multiplayer support ([ConnectX](https://github.com/Corona-Studio/ConnectX))

> Plans only; implementation has not started.

## Debugging

- Set `PCL_FORCE_APRIL=1` to trigger the April Fools easter egg (the launch button dodges the pointer) on any date, for testing
- `ModeDebug` maps to Settings → System → Debug mode: enables Trace logging and the log panel on the launch page

## License and credits

- Original PCL: Copyright © Chengdu Guapilong Technology Co., Ltd., developed by LTCat (龙腾猫跃). This is a non-official port; it follows the [LICENCE](LICENCE) and the PCL Repository Reasonable Use Guide, publishes its source, and keeps the original author's attribution and sponsorship link first on the About page.
- PCL-derived code (`PCL/`, `PCLCS/`) is covered by [LICENCE](LICENCE); new code (`PCL.Compat/`, `MeloongCore.Avalonia/`, `PCL.Tests/`, `tools/XamlGen/`) is under the [Apache License 2.0](LICENSE-APACHE) — see [NOTICE](NOTICE) for the full scope.
- Licenses and attribution for third-party fonts, icons, NuGet packages and packaging tools are listed in [THIRD-PARTY-LICENSES.md](THIRD-PARTY-LICENSES.md) (including the MiSans license notice).
