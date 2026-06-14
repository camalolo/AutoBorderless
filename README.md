# AutoBorderless

A lightweight Windows system tray tool that automatically converts windowed games to **borderless windowed** mode.

When a game is detected running in windowed mode at your desktop resolution, AutoBorderless strips its title bar and borders, and resizes it to fill the screen — giving you the immersion of fullscreen without the alt-tab drawbacks.

## How It Works

1. **Scans every 2 seconds** for top-level windows that have a title bar/caption.
2. **Detects games** by checking if the process has loaded DirectX (`d3d9.dll`, `d3d11.dll`, `d3d12.dll`), Vulkan (`vulkan-1.dll`), or OpenGL (`opengl32.dll`) — non-game apps are left alone.
3. **Verifies resolution** — only patches windows whose client area matches or exceeds the screen resolution.
4. **Patches the window** by removing `WS_CAPTION`, `WS_THICKFRAME`, and `WS_SYSMENU` styles, then resizing to fill the monitor.

## Features

- 🎮 **Universal** — works with any game that uses DirectX, Vulkan, or OpenGL
- 🚫 **No false positives** — graphics DLL detection ensures only games are patched
- 📋 **Config whitelist/blacklist** — manually include/exclude specific `.exe` files
- 🔔 **Tray notifications** — shows a balloon when a window is patched
- ⚡ **Lightweight** — single ~150KB exe (framework-dependent) or self-contained
- 🔄 **Auto re-patch** — if a game restores its window styles, it re-patches up to 3 times

## Installation

### Option A: Self-contained (no dependencies)

Download the latest release `AutoBorderless.exe` (69 MB) and run it — that's it.

### Option B: Build from source

```bash
git clone https://github.com/YOUR_USERNAME/AutoBorderless.git
cd AutoBorderless
dotnet build -c Release
```

Requires .NET 8 SDK.

## Usage

1. Launch **AutoBorderless.exe** — it appears as a tray icon.
2. Launch your game in **windowed mode** at your desktop resolution.
3. AutoBorderless patches it to borderless within 2 seconds.
4. A balloon notification confirms the patch.

### Tray Menu

- **Auto-patch enabled** — toggle detection on/off
- **Exit** — close the application

### Configuration

Create a config file at `%LOCALAPPDATA%\AutoBorderless\config.txt`:

```ini
# Force a process to be treated as a game
[whitelist]
mygame.exe

# Prevent a process from being patched
[blacklist]
someapp.exe
```

### Log File

Diagnostic log at `%LOCALAPPDATA%\AutoBorderless\log.txt`.

## Requirements

- Windows 10/11 (x64)
- .NET 8 runtime (only for the framework-dependent build)

## Limitations

- Games running in **exclusive fullscreen** are not affected (they don't have window chrome).
- Some games may **restore their window styles** after being patched — AutoBorderless retries up to 3 times, then gives up.
- Processes running as **administrator** require AutoBorderless to also run elevated for module enumeration and patching.

## License

MIT
