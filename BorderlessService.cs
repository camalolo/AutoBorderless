using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AutoBorderless;

/// <summary>
/// Scans for game windows running in windowed mode at desktop resolution
/// and patches them to be borderless (removes caption/borders, resizes to fill screen).
/// </summary>
internal class BorderlessService
{
    private readonly IntPtr _shellWindow;
    private readonly uint _ownProcessId;

    private readonly HashSet<IntPtr> _patchedWindows = new();
    private readonly Dictionary<IntPtr, int> _retryCounts = new();
    private const int MaxRetries = 3;

    // Cache: pid → (isGame, exeName). Cleared on each full scan cycle
    // to pick up newly loaded modules.
    private readonly Dictionary<uint, (bool isGame, string exeName)> _processCache = new();

    // DLLs that indicate a DirectX / Vulkan / OpenGL game engine.
    private static readonly HashSet<string> GraphicsDlls = new(StringComparer.OrdinalIgnoreCase)
    {
        "d3d9.dll", "d3d11.dll", "d3d12.dll",
        "dxgi.dll", "dxva2.dll",
        "opengl32.dll", "vulkan-1.dll",
        "d3dcompiler_43.dll", "d3dcompiler_47.dll",
    };

    private static readonly string LogPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AutoBorderless", "log.txt");

    private static readonly string ConfigPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AutoBorderless", "config.txt");

    private readonly HashSet<string> _whitelist = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _blacklist = new(StringComparer.OrdinalIgnoreCase);

    public int PatchedCount => _patchedWindows.Count;

    /// <summary>Raised when a window is patched. Parameter is the window title.</summary>
    public event Action<string>? WindowPatched;

    public BorderlessService()
    {
        _shellWindow = NativeMethods.GetShellWindow();
        _ownProcessId = (uint)Environment.ProcessId;
        LoadConfig();
    }

    /// <summary>Append a line to the log file.</summary>
    private static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath,
                $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch { }
    }

    public static string GetLogPath() => LogPath;

    // ── Config ──────────────────────────────────────────────────────

    /// <summary>
    /// Load whitelist/blacklist from config.txt.
    /// Format — one exe name per line, sections in brackets:
    ///   [whitelist]
    ///   mygame.exe
    ///   [blacklist]
    ///   someapp.exe
    /// </summary>
    private void LoadConfig()
    {
        try
        {
            if (!File.Exists(ConfigPath))
                return;

            HashSet<string>? current = null;

            foreach (string? line in File.ReadAllLines(ConfigPath))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#"))
                    continue;

                if (trimmed.Equals("[whitelist]", StringComparison.OrdinalIgnoreCase))
                {
                    current = _whitelist;
                    continue;
                }
                if (trimmed.Equals("[blacklist]", StringComparison.OrdinalIgnoreCase))
                {
                    current = _blacklist;
                    continue;
                }

                current?.Add(trimmed);
            }

            Log($"Config loaded: whitelist=[{string.Join(", ", _whitelist)}] blacklist=[{string.Join(", ", _blacklist)}]");
        }
        catch (Exception ex)
        {
            Log($"Config load error: {ex.Message}");
        }
    }

    // ── Process classification ──────────────────────────────────────

    /// <summary>
    /// Determine if a process is a game by checking if it has loaded
    /// DirectX / Vulkan / OpenGL DLLs. Falls back to config whitelist.
    /// </summary>
    private (bool isGame, string exeName) ClassifyProcess(uint pid)
    {
        if (_processCache.TryGetValue(pid, out var cached))
            return cached;

        string exeName = string.Empty;
        bool isGame = false;

        try
        {
            var modules = NativeMethods.GetProcessModules(pid);
            if (modules.Count > 0)
            {
                exeName = modules.FirstOrDefault() ?? string.Empty;
                isGame = modules.Overlaps(GraphicsDlls);
            }
        }
        catch { }

        if (!isGame && !string.IsNullOrEmpty(exeName))
        {
            string fileName = Path.GetFileName(exeName);
            if (_whitelist.Contains(fileName))
                isGame = true;
        }

        // Blacklist overrides everything
        if (!string.IsNullOrEmpty(exeName))
        {
            string fileName = Path.GetFileName(exeName);
            if (_blacklist.Contains(fileName))
                isGame = false;
        }

        _processCache[pid] = (isGame, exeName);
        return (isGame, exeName);
    }

    // ── Scan ────────────────────────────────────────────────────────

    /// <summary>
    /// Enumerate all top-level windows and patch any that look like a game
    /// running windowed at desktop resolution.
    /// </summary>
    public void Scan()
    {
        _processCache.Clear(); // refresh module lists each scan
        var candidates = new List<IntPtr>();

        NativeMethods.EnumWindows((hWnd, _) =>
        {
            // Skip the desktop / shell window
            if (hWnd == _shellWindow) return true;

            // Skip our own process windows
            NativeMethods.GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == _ownProcessId) return true;

            if (!NativeMethods.IsWindowVisible(hWnd)) return true;

            long style   = NativeMethods.GetWindowLong(hWnd, NativeMethods.GWL_STYLE);
            long exStyle = NativeMethods.GetWindowLong(hWnd, NativeMethods.GWL_EXSTYLE);

            // Only top-level windows
            if ((style & NativeMethods.WS_CHILD) != 0) return true;

            // Skip maximized / minimized
            if ((style & NativeMethods.WS_MAXIMIZE) != 0) return true;
            if ((style & NativeMethods.WS_MINIMIZE) != 0) return true;

            // Skip tool windows
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0) return true;

            // Must have a caption or thick-frame to strip
            bool hasCaption    = (style & NativeMethods.WS_CAPTION) != 0;
            bool hasThickFrame = (style & NativeMethods.WS_THICKFRAME) != 0;
            if (!hasCaption && !hasThickFrame) return true;

            // Must have a non-empty title
            string title = NativeMethods.GetWindowTitle(hWnd);
            if (string.IsNullOrWhiteSpace(title)) return true;

            // Size check: client area must match or exceed screen resolution
            if (!IsAtDesktopResolution(hWnd)) return true;

            // Game check: does the process have DirectX/Vulkan/OpenGL loaded?
            var (isGame, exeName) = ClassifyProcess(pid);

            Log($"  CANDIDATE hWnd={hWnd} pid={pid} exe=\"{exeName}\" title=\"{title}\" isGame={isGame}");

            if (!isGame) return true;

            candidates.Add(hWnd);
            return true;
        }, IntPtr.Zero);

        Log($"--- Scan: {candidates.Count} game candidates");

        foreach (var hWnd in candidates)
        {
            PatchWindow(hWnd);
        }
    }

    /// <summary>
    /// Check if the window's client area matches or exceeds the screen
    /// resolution (within a small tolerance for borders).
    /// </summary>
    private bool IsAtDesktopResolution(IntPtr hWnd)
    {
        NativeMethods.GetClientRect(hWnd, out var clientRect);

        Rectangle bounds = Screen.FromHandle(hWnd).Bounds;

        // Client area matches or exceeds screen in both dimensions
        return clientRect.Width  >= bounds.Width  - 8 &&
               clientRect.Height >= bounds.Height - 8;
    }

    /// <summary>
    /// Remove caption, thick-frame and system-menu styles, then resize the
    /// window to fill its screen.
    /// </summary>
    private void PatchWindow(IntPtr hWnd)
    {
        // If we've already patched this window, check if the game restored
        // its styles (some games do on focus / resize events). Limit retries
        // to avoid fighting an uncooperative game forever.
        if (_patchedWindows.Contains(hWnd))
        {
            long style = NativeMethods.GetWindowLong(hWnd, NativeMethods.GWL_STYLE);
            if ((style & NativeMethods.WS_CAPTION) == 0)
                return; // still borderless — nothing to do

            // Style came back — check retry budget
            _retryCounts.TryGetValue(hWnd, out int retries);
            if (retries >= MaxRetries)
                return;
            _retryCounts[hWnd] = retries + 1;
        }

        long currentStyle = NativeMethods.GetWindowLong(hWnd, NativeMethods.GWL_STYLE);

        // Strip the window-chrome styles
        currentStyle &= ~NativeMethods.WS_CAPTION;     // removes border + dialog frame
        currentStyle &= ~NativeMethods.WS_THICKFRAME;  // removes sizing border
        currentStyle &= ~NativeMethods.WS_SYSMENU;     // removes system menu / close button

        NativeMethods.SetWindowLong(hWnd, NativeMethods.GWL_STYLE, currentStyle);

        // Resize to fill the entire screen
        Rectangle bounds = Screen.FromHandle(hWnd).Bounds;
        NativeMethods.SetWindowPos(
            hWnd, NativeMethods.HWND_TOP,
            bounds.X, bounds.Y, bounds.Width, bounds.Height,
            NativeMethods.SWP_FRAMECHANGED | NativeMethods.SWP_SHOWWINDOW);

        _patchedWindows.Add(hWnd);

        string title = NativeMethods.GetWindowTitle(hWnd);
        Log($"  >>> PATCHED: \"{title}\" hWnd={hWnd}");
        WindowPatched?.Invoke(title);
    }

    /// <summary>Clear internal tracking (used when toggling the service off/on).</summary>
    public void Reset()
    {
        _patchedWindows.Clear();
        _retryCounts.Clear();
    }
}
