// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Configuration.Modding;

/// <summary>Something in <c>mods/</c> that cannot be used. A server throws <paramref name="Cause"/>; a client writes it down.</summary>
/// <param name="Place">The pack id, or the file or folder name when no id could be read.</param>
/// <param name="Reason">Why it cannot be used.</param>
/// <param name="Cause">What is wrong with it.</param>
/// <param name="Detail">The id the reason is about, or empty.</param>
internal sealed record ModScanFault(string Place, ModLeftOutReason Reason, Exception Cause, string Detail = "")
{
    // What a bad file on disk throws; anything else is a bug and is not hidden.
    public static bool IsBadFile(Exception ex) =>
        ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;
}
