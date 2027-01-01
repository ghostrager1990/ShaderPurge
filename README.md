<div align="center">

# ShaderPurge

**Universal GPU Driver, Direct3D & Game Engine Pipeline Cache Optimizer**

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform: Windows 10 / 11](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D6.svg)](https://microsoft.com)
[![.NET 9.0](https://img.shields.io/badge/.NET-9.0-512BD4.svg)](https://dotnet.microsoft.com/)

Flush corrupt and bloated graphics pipeline caches across AMD, NVIDIA, Intel, DirectX, and modern game launchers to eliminate micro-stutters, texture pop-in, and frametime drops.

</div>

---

## Overview

Modern 3D games precompile shaders into local driver and API caches to avoid runtime compilation hitches. Over time—especially after driver updates, game patches, or engine upgrades—these caches accumulate stale binary blobs, corrupt state objects, and bloated disk entries that induce frametime spikes and hitching.

**ShaderPurge** scans, classifies, and purges these cache targets across all major graphics APIs and launchers with zero risk to game installations.

---

## Features

* **Multi-Vendor GPU Support:** Deep cache discovery for **AMD Radeon** (`DxCache`, `DxcCache`, `OglCache`, `DVR`), **NVIDIA GeForce** (`NV_Cache`, `DXCache`, `GLCache`), and **Intel Arc / UHD** graphics.
* **DirectX 11 & 12 Universal Cache:** Cleans Windows Direct3D pipeline caches (`D3DSCache`).
* **Game Launchers & Engines:** Cleans embedded web and GPU caches for Steam, Ubisoft Connect, EA App, Epic Games, Battle.net, Riot Client, Xbox App, Discord (`GPUCache`), and Vulkan/Fossilize.
* **Dynamic Hardware Theming:** UI automatically detects and themes itself to match your active GPU vendor (Radeon Crimson, GeForce Green, Intel Blue).
* **Safe-Purge Engine:** Gracefully terminates running game launchers before purging to prevent file-in-use and access-denied conflicts.
* **Single-Instance Guard & Accurate Counting:** Named `Mutex` prevents duplicate copies/tray icons, and nested Steam shader caches are deduplicated in both the dashboard UI totals and automation size triggers.
* **Silent Elevated Startup:** Uses Windows Task Scheduler (`/SC ONLOGON /RL HIGHEST`, with `HKCU\...\Run` fallback) so startup launches silently in the tray without UAC prompts.
* **Background Automation:**
  * **Size Trigger:** Auto-purge when reclaimable storage exceeds a custom limit (`X MB / GB`).
  * **Scheduled Purge:** Set automated runs on a Daily, 3-Day, Weekly, or Monthly cadence at specific hours.
* **Custom Folder Support:** Add, scan, and monitor custom cache or game directory targets.
* **Light & Dark Theme:** Full Fluent Design interface with theme switching.

---

## Installation & Download

1. Visit the [Releases](https://github.com/ghostrager1990/ShaderPurge/releases) page and download one of the builds:
   * **`ShaderPurge-v1.2.0-win-x64.zip` (~73 MB):** Recommended — self-contained standalone build (no `.NET 9` runtime required).
   * **`ShaderPurge-v1.2.0-win-x64-slim.zip` (~4.9 MB):** Framework-dependent build for systems that already have **.NET 9 Desktop Runtime** installed.
2. Extract and run **`ShaderPurge.exe`** (requires Administrator elevation to purge protected driver directories).

---

## Building from Source

### Prerequisites
* Windows 10 / 11 (x64)
* [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
* Visual Studio 2022 or VS Code

### Build & Run
```bash
# Clone repository
git clone https://github.com/ghostrager1990/ShaderPurge.git
cd ShaderPurge

# Compile & Run
dotnet build
dotnet run
```

### Compile Standalone Single-File Binary
```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "./publish"
```

---

## Target Cache Locations

| Target | Category | Path |
| :--- | :--- | :--- |
| **DirectX D3DSCache** | Direct3D | `%LocalAppData%\D3DSCache` |
| **AMD Radeon DxCache** | GPU Driver | `%LocalAppData%\AMD\DxCache` |
| **AMD Radeon DxcCache** | GPU Raytracing | `%LocalAppData%\AMD\DxcCache` |
| **AMD Radeon OglCache** | OpenGL | `%LocalAppData%\AMD\OglCache` |
| **NVIDIA DXCache** | GPU Driver | `%LocalAppData%\NVIDIA\DXCache` |
| **NVIDIA GLCache** | OpenGL/Vulkan | `%LocalAppData%\NVIDIA Corporation\NV_Cache` |
| **Steam Web & UI Cache** | Launcher | `%LocalAppData%\Steam\htmlcache` |
| **Ubisoft Connect** | Launcher | `%LocalAppData%\Ubisoft Game Launcher\cache` |

---

## Tech Stack

* **Language & Framework:** C# / .NET 9.0 (WPF)
* **UI Controls:** `WPF-UI` (Fluent Design System)
* **Architecture:** MVVM (`CommunityToolkit.Mvvm`)
* **Privileges:** Windows UAC Manifest (`requireAdministrator`)

---

## License & Disclaimer

* **License:** Distributed under the [MIT License](LICENSE).
* **Disclaimer:** *ShaderPurge is an independent utility not affiliated with, endorsed by, or sponsored by Microsoft, AMD, NVIDIA, Intel, Valve, Epic Games, or Ubisoft. All product names, logos, and brands are property of their respective owners.*
