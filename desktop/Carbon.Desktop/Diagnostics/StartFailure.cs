// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.Abstractions.Diagnostics;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Diagnostics;

/// <summary>
/// What a fault that ends the client leaves: its stack in the log, an exit code, and, when no frame was ever drawn, a box
/// that says what failed and where the log is.
/// </summary>
/// <param name="diagnostics">Where the log is and whether the game had started.</param>
/// <param name="box">Shows the sentence; <see langword="null"/> where the system has no box for it.</param>
/// <param name="error">Where the stack is written.</param>
internal sealed class StartFailure(ClientDiagnostics diagnostics, IFailureBox? box, TextWriter error)
{
    /// <summary>The exit code of a client that ended on a fault.</summary>
    public const int ExitCode = 1;

    /// <summary>Records <paramref name="fault"/> and returns the exit code.</summary>
    public int Report(Exception fault)
    {
        ArgumentNullException.ThrowIfNull(fault);
        error.WriteLine($"[Fatal] {fault}");
        error.Flush();
        if (!diagnostics.HasDrawn)
        {
            box?.Show(GameText.Get("hud.window.app_title"), Sentence(fault, diagnostics.LogFolder));
        }

        return ExitCode;
    }

    private static string Sentence(Exception fault, string logFolder)
    {
        string reason = fault.Message.ReplaceLineEndings(" ").TrimEnd('.', ' ');
        string path = Path.Combine(logFolder, LogFile.FileName);
        try
        {
            return GameText.Format("client.start_failed", new TextArg("reason", reason), new TextArg("path", path));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return string.Join(Environment.NewLine, reason, path); // the words themselves are what is missing
        }
    }
}
