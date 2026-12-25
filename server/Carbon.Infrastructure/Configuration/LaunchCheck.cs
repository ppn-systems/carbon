// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Configuration;

/// <summary>The check of the whole, after every source.</summary>
internal static class LaunchCheck
{
    public static ServerLaunch Apply(ServerLaunch launch)
    {
        DatabaseSettings database = launch.Database;
        if (database.Provider == DatabaseProvider.Sqlite && string.IsNullOrWhiteSpace(database.ConnectionString))
        {
            database = database with { ConnectionString = HostRuntimeOptions.DefaultSqliteConnectionString };
        }

        // Audit SEC-4: Postgres has no default. A missing connection string (or leftover SQLite default) fails the boot
        // instead of using credentials written in source; the message names the variables and never echoes a value.
        if (database.Provider == DatabaseProvider.Postgres &&
            (string.IsNullOrWhiteSpace(database.ConnectionString) ||
             string.Equals(database.ConnectionString, HostRuntimeOptions.DefaultSqliteConnectionString, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "CARBON_DB_PROVIDER=postgres needs CARBON_DB_CONNECTION (an Npgsql connection string); there is no default. Leave CARBON_DB_PROVIDER unset for the local SQLite file.");
        }

        if (launch.Listeners.UdpPort == 0)
        {
            throw new InvalidOperationException("HostRuntime.UdpPort must be between 1 and 65535.");
        }

        if (launch.Entropy.EpochSeconds <= 0)
        {
            throw new InvalidOperationException("HostRuntime.GameplayEpochSeconds must be greater than 0.");
        }

        return launch.Accounts.MaxRegistrationsPerAddress < 0
            ? throw new InvalidOperationException("HostRuntime.MaxRegistrationsPerAddress must be 0 (no limit) or greater.")
            : launch with { Database = database };
    }
}
