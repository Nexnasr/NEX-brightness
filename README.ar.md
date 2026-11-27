# NEXbrightness

A lightweight, fast Windows system tray utility for adjusting screen **Brightness** and **Contrast** on the fly, complete with multi-monitor support, custom profiles, and global keyboard shortcuts.

![Windows](https://img.shields.io/badge/Platform-Windows%207%2F8%2F10%2F11-0078D6?logo=windows)
![.NET](https://img.shields.io/badge/.NET%20Framework-4.x-512BD4?logo=dotnet)
![License](https://img.shields.io/badge/License-MIT-green)

## ✨ Features

* **Instant Brightness & Contrast Control:** Smoothly adjust display gamma levels directly from a clean, modern popup in the System Tray.
* **Custom Profiles:** Create, edit, and switch between saved brightness/contrast presets (e.g., *Gaming*, *Night Reading*, *Daylight*).
* **Global Hotkeys:** Assign custom keyboard shortcuts (`Ctrl`, `Alt`, `Shift`, or `F1–F12`) to trigger profiles or reset display settings anytime—even while in full-screen games.
* **Multi-Monitor Support:** Target all connected displays at once or control each screen individually.
* **On-Screen Toast Notifications:** Clean visual confirmation whenever you switch profiles or reset your screen via hotkeys.
* **Lightweight & Native:** Built with C# and Windows Forms with minimal memory footprint and optional **Run at Windows Startup**.

## 📥 Download & Installation

1. Go to the [**Releases**](https://github.com/YOUR-USERNAME/NEXbrightness/releases) page.
2. Download the latest `NEXbrightness.exe` (or `.zip` archive).
3. Run `NEXbrightness.exe` — no installation required. Look for the sun icon in your Windows System Tray (bottom-right corner).

## 🚀 Usage

* **Left-click** the tray icon to open the quick adjustment popup.
* **Right-click** the tray icon to switch monitors, apply profiles, configure the reset hotkey, or toggle **Start with Windows**.
* **Reset Display:** Quickly restore brightness and contrast to `100%` from the tray menu or using your configured reset hotkey.

## 🛠️ Building from Source

### Requirements
* Windows 7 or later (Windows 10 / 11 recommended)
* [.NET Framework 4.x Developer Pack](https://dotnet.microsoft.com/)
* Visual Studio 2019 / 2022 (or `csc.exe` / MSBuild)

### Steps
```bash
git clone [https://github.com/YOUR-USERNAME/NEXbrightness.git](https://github.com/YOUR-USERNAME/NEXbrightness.git)
cd NEXbrightness