# AutoBorderless

Windows tray utility that automatically converts game windows running in
windowed mode at desktop resolution into borderless fullscreen. Written in C#
(.NET 8, Windows Forms, `WinExe` output — no console window).

## Build & Run

```sh
dotnet build -c Debug        # or Release
dotnet run -c Debug          # build + launch (produces bin/Debug/net8.0-windows/AutoBorderless.exe)
dotnet publish -c Release -r win-x64 --self-contained false  # produce deployable .exe
```

Target framework is `net8.0-windows`. Must build on Windows (Windows Forms
dependency). No test project exists.

## Architecture

Four source files, single project, flat structure (no folders):

- **`Program.cs`** — Entry point. Enforces single-instance via a named `Mutex`
  (`AutoBorderless_SingleInstance_3F7A`). Launches `TrayApplicationContext`.
- **`TrayApplicationContext.cs`** — Owns the `NotifyIcon`, context menu
  (toggle on/off, exit), and a `WinForms.Timer` that calls `_service.Scan()`
  every **2 seconds**. Generates the tray icon procedurally via `GDI+`
  (no `.ico` file asset).
- **`BorderlessService.cs`** — Core logic. `Scan()` enumerates all top-level
  windows via `EnumWindows`, filters for candidates that look like a game
  windowed at desktop resolution, then strips window chrome (`WS_CAPTION`,
  `WS_THICKFRAME`, `WS_SYSMENU`) and resizes to fill the screen. Tracks
  already-patched windows in a `HashSet` with a retry budget of 3 for games
  that restore their own styles.
- **`NativeMethods.cs`** — P/Invoke declarations for `user32.dll`. Provides
  `GetWindowLong`/`SetWindowLong` wrappers that dispatch to the correct
  `*32`/`*64` variant based on `IntPtr.Size` at runtime.

### Data flow

```
Timer tick (2s) → BorderlessService.Scan()
  → EnumWindows callback filters candidates
  → PatchWindow() strips styles + resizes
  → WindowPatched event → tray balloon notification
```

## Key Design Decisions (Gotchas)

- **Candidate detection is heuristic.** `BorderlessService.IsScreenFilling`
  checks two cases: client area ≈ screen resolution (tolerance 16px), or outer
  rect ≈ screen resolution (width tol 16px, height tol 50px to account for
  title bar). Changing these tolerances affects which windows get patched.
- **`ImplicitUsings` is disabled.** Every `using` directive must be explicit
  (`System`, `System.Windows.Forms`, etc.). Do not assume implicit imports.
- **`Nullable` is enabled.** Annotations and warnings are active.
- **No NuGet dependencies** — pure framework + Win32 P/Invoke only.
- **`GetWindowLong` masks to 32-bit** (`& 0xFFFFFFFFL`) because window styles
  are `DWORD`. Don't remove this mask when editing.
- **DPI awareness** is set to `SystemAware` in the `.csproj`
  (`ApplicationHighDpiMode`), not via `app.manifest`.
- The scan timer runs on the UI thread (WinForms timer). `Scan()` is
  synchronous; heavy work there will block the UI.
