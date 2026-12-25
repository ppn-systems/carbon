// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Infrastructure.Configuration;

/// <summary>The first source of a launch: the operator's file.</summary>
internal static class FileLaunch
{
    public static LaunchDraft Draft(HostRuntimeOptions file) =>
        new(new ServerLaunch
        {
            Database = new DatabaseSettings { Provider = file.Provider, ConnectionString = file.ConnectionString },
            World = new WorldTerrain { Seed = file.WorldSeed, TileSize = file.TileSize, Frequency = file.Frequency },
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
