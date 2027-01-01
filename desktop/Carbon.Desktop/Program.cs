// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.App.Diagnostics;
using Carbon.Desktop.Diagnostics;

namespace Carbon.Desktop;

/// <summary>
/// Entry point for the Carbon Desktop application.
/// </summary>
public static class Program
{
    /// <summary>Starts the Carbon Desktop window loop with environment-configured options.</summary>
    public static async Task<int> Main()
    {
        // Before the console is first touched: afterwards its streams are what they were then.
        if (OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable(ParentConsole.Variable) == "1")
        {
            ParentConsole.Join();
        }

        string playerFolder = PcMachine.PlayerFolder();
        string logFolder = Path.Combine(playerFolder, "logs");
        using ConsoleLog log = ConsoleLog.Open(logFolder, TimeProvider.System);
        log.TakeConsole();
        RunDiagnostics diagnostics = new(log.Ring, logFolder);
        AppDomain.CurrentDomain.UnhandledException += static (_, e) => Console.Error.WriteLine($"[Fatal] {e.ExceptionObject}");
        StartFailure failure = new(diagnostics, OperatingSystem.IsWindows() ? new WindowsFailureBox() : null, Console.Error);
        try
        {
            return await DesktopApplication.RunAsync(PcMachine.Options(playerFolder), diagnostics: diagnostics).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return failure.Report(ex);
        }
    }
}
