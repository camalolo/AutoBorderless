using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AutoBorderless;

/// <summary>
/// Manages the system-tray icon, context menu and the scan timer.
/// </summary>
internal class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _notifyIcon;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly BorderlessService _service;
    private readonly ToolStripMenuItem _toggleItem;
    private bool _enabled = true;

    public TrayApplicationContext()
    {
        _service = new BorderlessService();
        _service.WindowPatched += OnWindowPatched;

        _toggleItem = new ToolStripMenuItem("Auto-patch enabled", null, OnToggle)
        {
            Checked = _enabled
        };

        var exitItem = new ToolStripMenuItem("Exit", null, OnExit);

        var menu = new ContextMenuStrip();
        menu.Items.Add(_toggleItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = CreateIcon(),
            Visible = true,
            Text = "AutoBorderless",
            ContextMenuStrip = menu
        };

        _timer = new System.Windows.Forms.Timer { Interval = 2000 };
        _timer.Tick += (_, _) => { if (_enabled) _service.Scan(); };
        _timer.Start();

        // Do an initial scan right away
        _service.Scan();
    }

    private void OnWindowPatched(string title)
    {
        _notifyIcon.ShowBalloonTip(
            2000, "AutoBorderless",
            $"Made borderless: {title}",
            ToolTipIcon.Info);
    }

    private void OnToggle(object? sender, EventArgs e)
    {
        _enabled = !_enabled;
        _toggleItem.Checked = _enabled;

        if (!_enabled)
            _service.Reset();
    }

    private void OnExit(object? sender, EventArgs e)
    {
        _notifyIcon.Visible = false;
        _timer.Stop();
        Application.Exit();
    }

    /// <summary>
    /// Create a simple icon at runtime — a dark rounded square with a blue
    /// border to represent a "borderless window".
    /// </summary>
    private static Icon CreateIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Dark background
        using var bgBrush = new SolidBrush(Color.FromArgb(32, 32, 48));
        g.FillRectangle(bgBrush, 0, 0, 32, 32);

        // Blue border
        using var borderPen = new Pen(Color.DodgerBlue, 3);
        g.DrawRectangle(borderPen, 3, 3, 26, 26);

        // Inner window (lighter)
        using var innerBrush = new SolidBrush(Color.FromArgb(70, 70, 100));
        g.FillRectangle(innerBrush, 8, 8, 16, 16);

        return Icon.FromHandle(bmp.GetHicon());
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        base.Dispose(disposing);
    }
}
