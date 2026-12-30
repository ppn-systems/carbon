// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;

namespace Carbon.Desktop.Abstractions.Singleplayer.Storage;

/// <summary>Reads the lock a host holds on its world (<c>Carbon.Host</c>, <c>WorldLock</c>).</summary>
internal static class LocalWorldLock
{
    private const string FileName = "world.lock";

    /// <summary>Gets whether a host has the world in <paramref name="worldDirectory"/> open right now.</summary>
    public static bool IsHeld(string worldDirectory)
    {
        string path = Path.Combine(worldDirectory, FileName);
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
