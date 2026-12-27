// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Carbon.Desktop.Diagnostics;

/// <summary>The folder of the client's log, opened in the system's file browser.</summary>
internal sealed class LogFolder(string path)
{
    /// <summary>Makes the folder if it is missing and opens it; a failure is logged.</summary>
    public void Open()
    {
        try
        {
            _ = Directory.CreateDirectory(path);
            using Process? browser = Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            Console.Error.WriteLine($"[Log] The log folder could not be opened: {ex.Message}");
        }
    }
}
