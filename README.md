<div align="center">

# 📋 Clipboard History

**Never lose something you copied again.**
A lightweight Windows tray app that keeps a searchable history of your clipboard: text and images, with favorites, a global-hotkey quick popup and privacy controls.

[![Build](https://github.com/SAGEKRAVE/ClipboardHistory/actions/workflows/build.yml/badge.svg)](https://github.com/SAGEKRAVE/ClipboardHistory/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/SAGEKRAVE/ClipboardHistory?label=release)](https://github.com/SAGEKRAVE/ClipboardHistory/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/SAGEKRAVE/ClipboardHistory/total)](https://github.com/SAGEKRAVE/ClipboardHistory/releases)
![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4?logo=windows&logoColor=white)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

</div>

---

## ✨ Features

- **Automatic history**: records text (and optionally images) the moment you copy, using the Windows clipboard listener instead of polling
- **Quick popup**: summon your history anywhere with a configurable global hotkey
- **Favorites**: star the clips you want to keep
- **Search and browse**: clips are grouped by day and time in the main window
- **Images**: capture copied images with a configurable size limit, optionally paired with the text copied alongside them
- **System tray**: open the app, quick popup, settings, pause recording, clear the last 5 minutes, start with Windows, open the history folder, exit
- **Themes**: dark UI with a configurable accent color and optional UI sounds
- **Per-monitor DPI aware**: stays sharp on high-DPI and multi-monitor setups
- **Single instance**: launching it twice just points you to the tray icon

### 🔒 Privacy controls

- Honors the Windows *exclude from clipboard history* flag that apps such as password managers set
- **App blocklist**: never record anything copied from the apps you list
- **Pause recording** at any time from the tray
- **Clear last 5 minutes** with one click
- **Auto-expire**: old history is removed after a number of days you choose
- Minimum and maximum clip length settings (very long text is truncated)
- History is stored locally on your PC in a folder you can open from the tray menu

## 📥 Download

Get the latest build from the [**Releases**](https://github.com/SAGEKRAVE/ClipboardHistory/releases/latest) page:

| File | Description |
|---|---|
| `ClipboardHistory-win-x64.exe` | Self-contained. Just run it, no install needed. |
| `ClipboardHistory-win-x64-framework-dependent.exe` | Much smaller, but needs the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0). |
| `ClipboardHistory-src.zip` | Source code snapshot for that release. |
| `SHA256SUMS.txt` | Checksums to verify your download. |

> Windows SmartScreen may warn about an unsigned app. Choose **More info → Run anyway** if you trust the source, and verify the checksum first if you like.

### Command line

```text
ClipboardHistory.exe -Hidden     Start minimized to the tray (used by "Start with Windows")
```

## 🧰 Tech stack

| | |
|---|---|
| Language | C# |
| Framework | .NET 8 (`net8.0-windows`) |
| UI | WPF |
| System integration | Windows Forms (tray icon, clipboard), Win32 interop (clipboard listener, global hotkey) |
| DPI mode | Per-Monitor V2 |

## 🔨 Build from source

Requirements: Windows 10/11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
git clone https://github.com/SAGEKRAVE/ClipboardHistory.git
cd ClipboardHistory
dotnet run -c Release
```

Create a single-file executable:

```bash
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

## 🚀 CI/CD

| Workflow | What it does |
|---|---|
| **Build** | Restores, builds and publishes on every push and pull request to `main`, and uploads the exe as a build artifact |
| **Release** | When a release is published, builds the exe files and attaches them, a source zip and checksums to it |
| **CodeQL** | Weekly and on-push security scan of the C# code |
| **Dependabot** | Weekly updates for GitHub Actions and NuGet dependencies |

### Publishing a release

1. Go to **Releases → Draft a new release**
2. Create a version tag such as `v2.0.0` targeting `main`
3. Write the release notes and click **Publish release**
4. The **Release** workflow runs and attaches the exe files, source zip and checksums within a few minutes

You can also run the **Release** workflow manually from the **Actions** tab and enter a tag.

## 📁 Project layout

```
ClipboardHistory/
├── .github/                 # Workflows, Dependabot, issue and PR templates
├── Models/                  # Data types (e.g. ClipItem, AppConfig)
├── Services/                # Storage, theme, sound, logging, native helpers
├── Windows/                 # Main, popup and settings windows
├── App.xaml / App.xaml.cs   # Startup, tray icon, clipboard listener, hotkey
├── ClipboardHistory.csproj
├── LICENSE
└── README.md
```

## 🤝 Contributing

Contributions are welcome.

1. Fork the repo and create a branch: `git checkout -b feature/my-change`
2. Make your change and make sure `dotnet build -c Release` passes
3. Open a pull request using the template

Found a bug or have an idea? [Open an issue](https://github.com/SAGEKRAVE/ClipboardHistory/issues/new/choose).

## 📄 License

Released under the [MIT License](LICENSE).
