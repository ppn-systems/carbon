// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Hosting.Launch;
using Carbon.Hosting.Launch.Settings;

namespace Carbon.Host.Launch.Parsing;

/// <summary>The first source of a launch: the operator's file.</summary>
internal static class FileLaunch
{
    public static LaunchDraft Draft(HostRuntimeOptions file) =>
        new(new ServerLaunch
        {
            Database = new DatabaseSettings { Directory = file.DatabaseDirectory },
            WorldSeed = file.WorldSeed,
            Listeners = new ListenerSettings { UdpPort = file.UdpPort, WebSocketEnabled = file.EnableWebSocket },
            Content = new ContentSettings
            {
                ConfigDirectory = file.ConfigDirectory,
                ModsDirectory = file.ModsDirectory,
                HotReload = file.ConfigHotReload,
            },
            Entropy = new GameplayEntropySettings { EpochSeconds = file.GameplayEpochSeconds },
            Accounts = new AccountSettings
            {
                Owners = file.OwnerAccounts,
                MaxRegistrationsPerAddress = file.MaxRegistrationsPerAddress,
            },
        });
}
