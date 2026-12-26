// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Host.Lifecycle;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence;

namespace Carbon.Host.Composition;

/// <summary>Locks a local world, opens its database and checks that the database fits this server and these settings.</summary>
internal static class StoreStep
{
    /// <summary>Opens the stores; a database that does not fit is left as it was.</summary>
    /// <exception cref="RefusedStartException">The world is open elsewhere, or the database does not fit.</exception>
    public static async Task<HostStores> OpenAsync(ServerLaunch launch)
    {
        FileStream? worldLock = null;
        PersistenceStores? stores = null;
        bool opened = false;
        try
        {
            (worldLock, stores) = await LockAndOpenAsync(launch).ConfigureAwait(false);
            await EnsureSchemaAsync(stores).ConfigureAwait(false);

            opened = true;
            return new HostStores(worldLock, stores);
        }
        finally
        {
            if (!opened)
            {
                stores?.Dispose();
                await DisposeAsync(worldLock).ConfigureAwait(false);
            }
        }
    }

    private static async Task<(FileStream? WorldLock, PersistenceStores Stores)> LockAndOpenAsync(ServerLaunch launch)
    {
        // A local world is one SQLite file that the host holds in memory and writes whole, so only one host may have it.
        bool isLocalWorld = launch.Singleplayer is not null && launch.Database.Provider == DatabaseProvider.Sqlite;
        FileStream? worldLock = null;
        bool opened = false;
        try
        {
            if (isLocalWorld)
            {
                worldLock = await WorldLock.TryAcquireAsync(launch.Database.ConnectionString, WorldLock.OldHostWait).ConfigureAwait(false)
                    ?? throw new RefusedStartException(HostExitCode.WorldInUse, "This world is already open in another game.");
            }

            PersistenceStores stores = PersistenceStoreFactory.Create(launch.Database.Provider, launch.Database.ConnectionString);
            opened = true;
            return (worldLock, stores);
        }
        catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or FormatException)
        {
            // The driver's message can quote a piece of the connection string, and with it a piece of a password.
            throw new RefusedStartException("CARBON_DB_CONNECTION is not a connection string the database understands.");
        }
        finally
        {
            if (!opened)
            {
                await DisposeAsync(worldLock).ConfigureAwait(false);
            }
        }
    }

    private static async Task EnsureSchemaAsync(PersistenceStores stores)
    {
        try
        {
            await stores.Schema.EnsureAsync().ConfigureAwait(false);
        }
        catch (SchemaVersionException refused)
        {
            // ADR-119 D2: the operator's data is never changed or deleted to make room.
            throw new RefusedStartException(HostExitCode.SchemaMismatch, refused.Message, refused);
        }
    }

    private static ValueTask DisposeAsync(FileStream? worldLock) => worldLock?.DisposeAsync() ?? ValueTask.CompletedTask;
}
