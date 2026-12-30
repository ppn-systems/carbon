// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>The one folder of the player's files, <c>Carbon</c> in the user's local application data.</summary>
public static class PlayerDataFolder
{
    // Asked once, and not verified: a folder that is not there yet still has its place, and without this the system
    // answers an empty string there, which would put the files into the folder the client was started from. It also
    // keeps the disk out of whoever asks on a frame.
    private static readonly string s_folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "Carbon");

    /// <summary>The path of a file or folder of the player, given its names under the folder.</summary>
    public static string Of(params ReadOnlySpan<string> parts) => Path.Combine([s_folder, .. parts]);
}
