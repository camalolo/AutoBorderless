using System;
using System.Threading;
using System.Windows.Forms;

namespace AutoBorderless;

internal static class Program
{
    private const string MutexName = "AutoBorderless_SingleInstance_3F7A";

    [STAThread]
    static void Main()
    {
        // Prevent multiple instances
        using var mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
            return;

        ApplicationConfiguration.Initialize();
        System.IO.Directory.CreateDirectory(
            System.IO.Path.GetDirectoryName(BorderlessService.GetLogPath())!);
        System.IO.File.AppendAllText(BorderlessService.GetLogPath(),
            $"{new string('=', 60)}{Environment.NewLine}" +
            $"AutoBorderless started at {DateTime.Now:yyyy-MM-dd HH:mm:ss}{Environment.NewLine}" +
            $"Log file: {BorderlessService.GetLogPath()}{Environment.NewLine}");
        Application.Run(new TrayApplicationContext());
    }
}
