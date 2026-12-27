// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Carbon.Desktop.Diagnostics;

/// <summary>
/// For whoever starts the window program from a terminal: joins the console it was started from, so that the lines show
/// there. It never opens a console of its own.
/// </summary>
internal static partial class ParentConsole
{
    /// <summary>The variable that asks for it.</summary>
    public const string Variable = "CARBON_LOG_TO_CONSOLE";

    private const uint Parent = 0xFFFFFFFF;

    /// <summary>Joins the parent's console; with none there is nothing to join and nothing changes.</summary>
    [SupportedOSPlatform("windows")]
    public static void Join() => _ = AttachConsole(Parent);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(uint processId);
}
