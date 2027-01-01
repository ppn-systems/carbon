// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.ComponentModel;
using System.IO;

namespace Carbon.Desktop.Diagnostics;

/// <summary>The folder of the client's log, shown in the system's file browser.</summary>
/// <param name="path">The folder.</param>
/// <param name="show">How the machine shows a folder.</param>
internal sealed class LogFolder(string path, Func<string, bool> show)
{
    /// <summary>Makes the folder if it is missing and opens it; a failure is logged.</summary>
    public void Open()
    {
        try
        {
            _ = Directory.CreateDirectory(path);
            _ = show(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            Console.Error.WriteLine($"[Log] The log folder could not be opened: {ex.Message}");
        }
    }
}
