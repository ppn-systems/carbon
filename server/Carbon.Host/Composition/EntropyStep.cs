// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Application.World.Entropy;
using Carbon.Infrastructure.Configuration;
using Carbon.Simulation.Clock;

namespace Carbon.Host.Composition;

/// <summary>Loads what gameplay rolls are keyed with, once the database has been found to fit the worlds.</summary>
internal static class EntropyStep
{
    /// <summary>
    /// ADR-026: gameplay rolls use a server-only secret (persisted per world, or injected for tests and replays), never the
    /// public world seed. The secret is never logged.
    /// </summary>
    public static Task<GameplayEntropy> LoadAsync(HostStores stores, ServerLaunch launch) =>
        GameplayEntropy.LoadAsync(
            stores.Stores.GameplaySecrets,
            launch.Entropy.Secret,
            launch.Entropy.BootSalt,
            FixedTickClock.WorldTickRate,
            launch.Entropy.EpochSeconds);
}
