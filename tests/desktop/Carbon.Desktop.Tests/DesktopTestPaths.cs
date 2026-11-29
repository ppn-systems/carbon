// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;

namespace Carbon.Desktop.Tests;

internal static class DesktopTestPaths
{
    public static string FindRepoRoot(string startPath)
    {
        DirectoryInfo? cursor = new(startPath);
        while (cursor is not null)
        {
            if (File.Exists(Path.Combine(cursor.FullName, "Carbon.slnx")))
            {
                return cursor.FullName;
            }

            cursor = cursor.Parent;
        }

        return Path.GetFullPath(Path.Combine(startPath, "..", ".."));
    }
}
