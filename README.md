<div align="center">

<img src="Assets/logo.png" alt="ShaderPurge Logo" width="76">

# ShaderPurge

**Kill micro-stutter. Reclaim gigabytes. Keep your GPU caches fresh.**

Universal GPU Driver, Direct3D, Vulkan & Game Engine Pipeline Cache Optimizer for Windows 10/11.

[![Release](https://img.shields.io/github/v/release/ghostrager1990/ShaderPurge?color=FF4655&style=flat-square&logo=github)](https://github.com/ghostrager1990/ShaderPurge/releases)
[![CI](https://img.shields.io/github/actions/workflow/status/ghostrager1990/ShaderPurge/build.yml?branch=main&style=flat-square&label=build)](https://github.com/ghostrager1990/ShaderPurge/actions)
[![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=flat-square&logo=windows)](https://microsoft.com)
[![.NET](https://img.shields.io/badge/.NET-9.0%20WPF-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue?style=flat-square)](LICENSE)

<br>

<img src="screenshots/dashboard-dark.png" alt="ShaderPurge Dashboard (Dark Theme)" width="880">

</div>

<details>
<summary><b>📸 More Screenshots (Light Theme & Automation Settings)</b></summary>
<br>
<p align="center">
  <img src="screenshots/dashboard-light.png" alt="ShaderPurge Dashboard (Light Theme)" width="49%">
  <img src="screenshots/settings-dark.png" alt="ShaderPurge Settings & Automation" width="49%">
</p>
</details>

---

## ⚡ Why ShaderPurge?

Every driver update, game patch, and engine upgrade leaves behind **stale, bloated, or corrupted shader binaries** that quietly eat gigabytes of SSD space and trigger **frametime spikes, hitching, and micro-stutters**.

**ShaderPurge** scans, classifies, and safely wipes them across every major GPU vendor, graphics API, and game launcher—with **zero risk to your installed games**.

---

## ✨ Highlights

| Feature | What It Gives You |
| :--- | :--- |
| **🎨 Hardware-Adaptive UI** | Automatically detects your GPU (64-bit VRAM) and themes the UI in **Radeon Crimson**, **GeForce Green**, or **Intel Blue**—with full **Dark & Light** mode. |
| **🧹 Deep Multi-Vendor Scan** | Cleans **AMD**, **NVIDIA**, **Intel**, **DirectX 11/12**, **Vulkan/Fossilize**, **Steam** (per-game AppIDs), **Epic**, **Ubisoft**, **EA**, **Battle.net**, **Riot Client**, **Xbox App**, and **Discord `GPUCache`**. |
| **🛡️ Safe-Purge Engine** | Gracefully closes running game launchers before purging to avoid locked files—then lets you **relaunch them in one click**. |
| **⏱️ Hands-Free Automation** | Set a **storage size trigger** (e.g. auto-purge over `500 MB / 5 GB`) or a **schedule** (Daily, 3-Day, Weekly, Monthly). |
| **🚀 Silent Elevated Startup** | Uses Windows Task Scheduler (`/SC ONLOGON /RL HIGHEST`, with `HKCU\...\Run` fallback) to start quietly in your tray with no UAC nagging. |
| **🔒 Built-In Safety** | Named `Mutex` single-instance guard, deduplicated Steam cache totals, drag-and-drop custom folders, and automated CI unit tests. |

---

## 🚀 Download & Run

Grab the latest build from **[Releases](https://github.com/ghostrager1990/ShaderPurge/releases)**:

| Package | Size | Best For |
| :--- | :--- | :--- |
| **`ShaderPurge-v1.2.0-win-x64.zip`** | ~73 MB | Standalone — **no `.NET 9` runtime required** |
| **`ShaderPurge-v1.2.0-win-x64-slim.zip`** | ~4.9 MB | Systems that already have **.NET 9 Desktop Runtime** |

1. Extract the zip anywhere on your PC.
2. Run **`ShaderPurge.exe`** (prompts for Administrator via manifest so it can clean protected driver caches).
3. Click **Quick Scan**, review your reclaimable space, and hit **Purge Selected**.

> [!TIP]
> After purging, your first few minutes in a game may briefly rebuild fresh shaders—after that, frametimes settle cleanly with zero stale bloat left behind.

> [!NOTE]
> **Windows SmartScreen warning?** Because this is a free, open-source solo project without a paid Authenticode certificate, Windows may show *"Windows protected your PC"* on first launch. Click **More info → Run anyway**—all release zips are built transparently from this source code by GitHub Actions, and you can scan any file on [VirusTotal](https://www.virustotal.com/) or build from source yourself.

---

## 🎯 Supported Cache Targets

| Category | Targets |
| :--- | :--- |
| **AMD Radeon** | `DxCache`, `GLCache`, `DxcCache` (DXR), `OglCache`, `DVR` |
| **NVIDIA GeForce** | `DXCache`, `GLCache`, `ComputeCache`, `NV_Cache` (Local / ProgramData / Temp) |
| **Intel Arc & UHD** | `ShaderCache`, Processor Graphics `Cache`, `IGC` |
| **DirectX & Vulkan** | `D3DSCache`, `D3DDriverCache`, DirectX Graphics Cache, Vulkan/Fossilize (`LocalAppData` & `ProgramData`) |
| **Launchers & Engines** | Steam (root + per-game AppIDs + web cache), Unreal Engine DDC, Epic Games, Battle.net, EA Desktop, Ubisoft Connect, Riot Client, Xbox App, Discord `GPUCache` |
| **Custom Folders** | Add any game or engine cache folder via **+ Custom Folder** or **drag & drop** |

---

## 🛠️ Building from Source

```bash
git clone https://github.com/ghostrager1990/ShaderPurge.git
cd ShaderPurge

# Build & run tests
dotnet build ShaderPurge.csproj -c Release
dotnet test ShaderPurge.Tests/ShaderPurge.Tests.csproj -c Release

# Publish standalone single-file exe
dotnet publish ShaderPurge.csproj -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish
```

**Tech Stack:** C# · .NET 9.0 (WPF) · [WPF-UI](https://github.com/lepoco/wpfui) · CommunityToolkit.Mvvm · MSTest · GitHub Actions

---

## 📄 License & Disclaimer

* Licensed under the **[MIT License](LICENSE)**.
* *ShaderPurge is an independent utility not affiliated with, endorsed by, or sponsored by Microsoft, AMD, NVIDIA, Intel, Valve, Epic Games, Riot Games, Discord, or Ubisoft. All product names, logos, and brands are property of their respective owners.*
