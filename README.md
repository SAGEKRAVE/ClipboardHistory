<div align="center">

# 📋 ClipboardHistory

**Never lose something you copied again.**
A lightweight Windows app that keeps a searchable history of your clipboard.

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4?logo=windows&logoColor=white)
![UI](https://img.shields.io/badge/UI-WPF-5C2D91)
![License](https://img.shields.io/badge/license-MIT-green)

</div>

---

## ✨ Overview

Windows remembers only the last thing you copied. **ClipboardHistory** runs quietly in the background, records what you copy, and lets you bring back any earlier item in a couple of clicks.

- 🗂️ **History of copied items**, most recent first
- ♻️ **Re-copy any entry** back to the clipboard
- 🖥️ **Native WPF interface** that stays sharp on high-DPI, multi-monitor setups
- 🔔 **Runs in the background** with Windows Forms integration (tray, notifications)
- ⚡ **Fast and lightweight**, built on .NET 8

> Trim or extend this list to match the features currently in your build.

## 🧰 Tech Stack

| | |
|---|---|
| Language | C# |
| Framework | .NET 8 (`net8.0-windows`) |
| UI | WPF |
| System integration | Windows Forms |
| DPI mode | Per-Monitor V2 |

## 🚀 Quick Start

**Prerequisites:** Windows 10/11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
git clone <your-repository-url>
cd ClipboardHistory
dotnet run -c Release
```

## 🔨 Build & Publish

```bash
# Build
dotnet build -c Release

# Self-contained single-file executable (no .NET install needed)
dotnet publish -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -o publish
```

The executable is written to `publish/ClipboardHistory.exe`.

## 📁 Project Layout

```
ClipboardHistory/
├── ClipboardHistory.csproj
├── App.xaml(.cs)          # Entry point
├── MainWindow.xaml(.cs)   # History window
└── ...
```

## 🔒 Privacy

Clipboard data can include passwords and other sensitive content. Review how and where history is stored, and clear it when needed.

## 🤝 Contributing

Contributions are welcome!

1. Fork the repo
2. Create a branch: `git checkout -b feature/my-change`
3. Commit and push
4. Open a pull request

## 📄 License

Distributed under the MIT License. See `LICENSE` for details.
