// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Runtime.Launch.Settings;

namespace Carbon.Runtime.Launch;

/// <summary>What holds of every launch, whoever made it: the shell from its sources, or a program that embeds the server.</summary>
internal static class LaunchCheck
{
    /// <summary>What a start says that refuses a launch without one.</summary>
    public const string SecretRequired = "Singleplayer mode requires CARBON_SINGLEPLAYER_SECRET (at least 16 characters).";

    private const int ShortestSecret = 16;

    /// <summary>
    /// What a singleplayer world is (ADR-064): no WebSocket listener, no config watching. On a public server nothing changes.
    /// </summary>
    public static ServerLaunch AsWhatItIs(ServerLaunch launch) =>
        launch.Singleplayer is null
            ? launch
            : launch with
            {
                Listeners = launch.Listeners with { WebSocketEnabled = false, WebSocketPort = 0 },
                Content = launch.Content with { HotReload = false },
            };

    /// <summary>The check of the whole.</summary>
    /// <exception cref="RefusedSettingException">The server cannot run with it.</exception>
    public static ServerLaunch Apply(ServerLaunch launch)
    {
        DatabaseSettings database = launch.Database;
        if (string.IsNullOrWhiteSpace(database.Directory))
        {
            database = database with { Directory = HostRuntimeOptions.DefaultDatabaseDirectory };
        }

        if (launch.Listeners.UdpPort == 0)
        {
            throw new RefusedSettingException("HostRuntime.UdpPort must be between 1 and 65535.");
        }

        if (launch.Entropy.EpochSeconds <= 0)
        {
            throw new RefusedSettingException("HostRuntime.GameplayEpochSeconds must be greater than 0.");
        }

        return launch.Accounts.MaxRegistrationsPerAddress < 0
            ? throw new RefusedSettingException("HostRuntime.MaxRegistrationsPerAddress must be 0 (no limit) or greater.")
            : launch with { Database = database };
    }

    /// <summary>The secret of a launch holds for every local world (ADR-064).</summary>
    public static bool LacksSecret(ServerLaunch launch) => launch.Singleplayer is { Secret.Length: < ShortestSecret };
}
