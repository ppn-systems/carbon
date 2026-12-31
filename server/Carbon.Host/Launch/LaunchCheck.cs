// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Launch.Settings;

namespace Carbon.Host.Launch;

/// <summary>The check of the whole, after every source.</summary>
internal static class LaunchCheck
{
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
}
