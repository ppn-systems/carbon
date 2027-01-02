// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Launch;
using Carbon.Runtime.Lifecycle;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Locks a local world, opens its database and checks that the database fits this server and these settings.</summary>
internal static class StoreStep
{
    /// <summary>Opens the database; a directory that does not fit is left as it was.</summary>
    /// <exception cref="RefusedStartException">The world is open elsewhere, or the database does not fit.</exception>
    public static async Task<ServerStores> OpenAsync(ServerLaunch launch)
    {
        FileStream? worldLock = null;
        CarbonDatabase? database = null;
        try
        {
            if (launch.LocalWorld is not null)
            {
                worldLock = await WorldLock.TryAcquireAsync(launch.Database.Directory, WorldLock.OldServerWait).ConfigureAwait(false)
                    ?? throw new RefusedStartException(ServerExitCode.WorldInUse, "This world is already open in another game.");
            }

            DatabaseMemory memory = launch.LocalWorld is null ? DatabaseMemory.DedicatedServer : DatabaseMemory.LocalWorld;
            try
            {
                database = CarbonDatabase.OpenDirectory(launch.Database.Directory, memory: memory);
            }
            catch (SchemaVersionException refused)
            {
                // ADR-119 D2: the operator's data is never changed or deleted to make room.
                throw new RefusedStartException(ServerExitCode.SchemaMismatch, refused.Message, refused);
            }

            ServerStores stores = new(worldLock, database);
            worldLock = null;
            database = null;
            return stores;
        }
        finally
        {
            database?.Dispose();
            if (worldLock is not null)
            {
                await worldLock.DisposeAsync().ConfigureAwait(false);
            }
        }
    }
}
