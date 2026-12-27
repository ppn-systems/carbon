// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Carbon.Desktop.Diagnostics;

/// <summary>The system's message box of Windows.</summary>
[SupportedOSPlatform("windows")]
internal sealed partial class WindowsFailureBox : IFailureBox
{
    private const uint ErrorIcon = 0x10;
    private const uint ToForeground = 0x10000;

    /// <inheritdoc/>
    public void Show(string title, string text) => _ = MessageBox(0, text, title, ErrorIcon | ToForeground);

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MessageBox(nint owner, string text, string caption, uint type);
}
