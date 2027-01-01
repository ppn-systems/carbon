// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Configuration.Modding;
using Carbon.Economy;
using Carbon.Hosting.Launch;
using Carbon.Hosting.Lifecycle.Operations;
using Nalix.Environment.Configuration;
using Nalix.Environment.IO;
using Nalix.Observability;

namespace Carbon.Host.Lifecycle;

/// <summary>The folders of this program: what the operator named, else what lies beside it.</summary>
internal static class HostFolders
{
    /// <summary>
    /// Returns the launch with its content folders found, and the folders the server writes to. A config folder that is
    /// not found stays empty, which the server refuses.
    /// </summary>
    public static (ServerLaunch Launch, ServerFolders Folders) Resolve(ServerLaunch launch)
    {
        // The resources/config (or a config folder copied next to the binaries) found from the executable directory, then
        // from the working directory.
        string config = launch.Content.ConfigDirectory.Length > 0
            ? launch.Content.ConfigDirectory
            : GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)
                ?? GameEconomy.FindConfigDirectory(Environment.CurrentDirectory)
                ?? string.Empty;
        string mods = config.Length > 0 ? ModDirectoryLocator.Resolve(launch.Content.ModsDirectory, config) ?? string.Empty : string.Empty;

        return (
            launch with { Content = launch.Content with { ConfigDirectory = config, ModsDirectory = mods } },
            new ServerFolders
            {
                Settings = Path.GetDirectoryName(Path.GetFullPath(ConfigurationManager.Instance.ConfigFilePath))!,
                Observability = launch.Singleplayer is null
                    ? new ObservabilityPaths(ObservabilityKey.DefaultPath, Path.Combine(Directories.DataDirectory, "observability-history"))
                    : null,
                HeartbeatFile = launch.Singleplayer is null ? HeartbeatFile.DefaultPath : null,
            });
    }
}
