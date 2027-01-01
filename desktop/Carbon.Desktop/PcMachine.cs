// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.Configuration.Modding;

namespace Carbon.Desktop;

/// <summary>What the PC answers about its folders, made here and handed to the app (ADR-221 D4).</summary>
internal static class PcMachine
{
    /// <summary>Gets the one folder of the player's files, <c>Carbon</c> in the user's local application data.</summary>
    /// <exception cref="InvalidOperationException">The system names no folder for the user's data.</exception>
    public static string PlayerFolder() => PlayerFolderIn(LocalData());

    /// <summary>
    /// Gets the folder of the logs: <c>logs</c> in the player's folder, or in <c>Carbon</c> of the temporary folder where
    /// the system names none, so that the start which then fails still has a log to name.
    /// </summary>
    public static string LogFolder() => LogFolderIn(LocalData());

    /// <summary><see cref="PlayerFolder"/> for the system's answer <paramref name="localData"/>.</summary>
    internal static string PlayerFolderIn(string localData) =>
        // An empty answer is refused, or the files would go into the folder the client was started from.
        localData.Length > 0
            ? Path.Combine(localData, "Carbon")
            : throw new InvalidOperationException("The system names no folder for the user's data.");

    /// <summary><see cref="LogFolder"/> for the system's answer <paramref name="localData"/>.</summary>
    internal static string LogFolderIn(string localData) => Path.Combine(
        localData.Length > 0 ? PlayerFolderIn(localData) : Path.Combine(Path.GetTempPath(), "Carbon"),
        "logs");

    /// <summary>Gets where the resources of the PC may lie: beside the executable, then from the working directory.</summary>
    public static ResourceRoots Resources() => new(AppContext.BaseDirectory, Directory.GetCurrentDirectory());

    /// <summary>Reads how the client is started, over the folders of this PC.</summary>
    /// <param name="playerFolder">The answer of <see cref="PlayerFolder"/>.</param>
    public static DesktopOptions Options(string playerFolder) => DesktopOptions.FromEnvironment(
        new PathOptions(playerFolder, static set => ModDirectoryLocator.Resolve(set)),
        Resources());

    // Not verified: a folder that is not there yet still has its place, and without this the system answers an empty
    // string there.
    private static string LocalData() =>
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
}
