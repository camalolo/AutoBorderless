using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace AutoBorderless;

/// <summary>
/// Win32 API declarations for window enumeration and manipulation.
/// </summary>
internal static class NativeMethods
{
    // --- Window styles ---
    public const long WS_CHILD       = 0x40000000L;
    public const long WS_VISIBLE     = 0x10000000L;
    public const long WS_MINIMIZE    = 0x20000000L;
    public const long WS_MAXIMIZE    = 0x01000000L;
    public const long WS_CAPTION     = 0x00C00000L;  // WS_BORDER | WS_DLGFRAME
    public const long WS_THICKFRAME  = 0x00040000L;
    public const long WS_SYSMENU     = 0x00080000L;
    public const long WS_MINIMIZEBOX = 0x00020000L;
    public const long WS_MAXIMIZEBOX = 0x00010000L;
    public const long WS_POPUP       = 0x80000000L;

    // --- Extended window styles ---
    public const long WS_EX_TOOLWINDOW = 0x00000080L;
    public const long WS_EX_NOACTIVATE = 0x08000000L;

    // --- GetWindowLong indices ---
    public const int GWL_STYLE   = -16;
    public const int GWL_EXSTYLE = -20;

    // --- SetWindowPos flags ---
    public const uint SWP_NOZORDER     = 0x0004;
    public const uint SWP_NOACTIVATE   = 0x0010;
    public const uint SWP_FRAMECHANGED = 0x0020;
    public const uint SWP_SHOWWINDOW   = 0x0040;

    public static readonly IntPtr HWND_TOP    = IntPtr.Zero;
    public static readonly IntPtr HWND_TOPMOST = new(-1);

    // --- ShowWindow commands ---
    public const int SW_RESTORE = 9;
    public const int SW_SHOW    = 5;

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public int Width  => Right - Left;
        public int Height => Bottom - Top;
    }

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    public static extern IntPtr GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    public static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    public static extern IntPtr SetWindowLong32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    public static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    // --- Convenience wrappers that work on both 32-bit and 64-bit ---

    public static long GetWindowLong(IntPtr hWnd, int nIndex)
    {
        IntPtr result = IntPtr.Size == 8
            ? GetWindowLongPtr64(hWnd, nIndex)
            : GetWindowLong32(hWnd, nIndex);
        return result.ToInt64() & 0xFFFFFFFFL; // styles are DWORD
    }

    public static long SetWindowLong(IntPtr hWnd, int nIndex, long value)
    {
        IntPtr ptr = new(value);
        IntPtr result = IntPtr.Size == 8
            ? SetWindowLongPtr64(hWnd, nIndex, ptr)
            : SetWindowLong32(hWnd, nIndex, ptr);
        return result.ToInt64();
    }

    // --- Toolhelp32 (module enumeration) ---
    public const uint TH32CS_SNAPMODULE   = 0x00000008;
    public const uint TH32CS_SNAPMODULE32 = 0x00000010;
    public const int MAX_MODULE_NAME32 = 255;
    public const int INVALID_HANDLE_VALUE = -1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MODULEENTRY32W
    {
        public uint dwSize;
        public uint th32ModuleID;
        public uint th32ProcessID;
        public uint GlblcntUsage;
        public uint ProccntUsage;
        public IntPtr modBaseAddr;
        public uint modBaseSize;
        public IntPtr hModule;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szModule;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExePath;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "Module32FirstW")]
    public static extern bool Module32FirstW(IntPtr hSnapshot, ref MODULEENTRY32W lpme);

    [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "Module32NextW")]
    public static extern bool Module32NextW(IntPtr hSnapshot, ref MODULEENTRY32W lpme);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr hObject);

    /// <summary>Get the window title, or empty string if none.</summary>
    public static string GetWindowTitle(IntPtr hWnd)
    {
        int length = GetWindowTextLength(hWnd);
        if (length == 0) return string.Empty;
        var sb = new StringBuilder(length + 1);
        GetWindowText(hWnd, sb, sb.Capacity);
        return sb.ToString();
    }

    /// <summary>
    /// Enumerate the loaded module (DLL) names for a given process.
    /// Returns an empty set if access is denied (e.g. elevated process).
    /// </summary>
    public static HashSet<string> GetProcessModules(uint processId)
    {
        var modules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        IntPtr snapshot = CreateToolhelp32Snapshot(
            TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, processId);
        if (snapshot == new IntPtr(INVALID_HANDLE_VALUE))
            return modules;

        var entry = new MODULEENTRY32W { dwSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MODULEENTRY32W>() };

        try
        {
            if (Module32FirstW(snapshot, ref entry))
            {
                do
                {
                    modules.Add(entry.szModule);
                }
                while (Module32NextW(snapshot, ref entry));
            }
        }
        finally
        {
            CloseHandle(snapshot);
        }

        return modules;
    }
}
