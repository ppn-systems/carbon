// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>Reads the lock a host holds on its world database (<c>Carbon.Host</c>, <c>WorldLock</c>).</summary>
internal static class LocalWorldLock
{
    private const string FileSuffix = ".lock";

    /// <summary>Gets whether a host has the world of <paramref name="databasePath"/> open right now.</summary>
    public static bool IsHeld(string databasePath)
    {
        string path = databasePath + FileSuffix;
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            using FileStream probe = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }
}
