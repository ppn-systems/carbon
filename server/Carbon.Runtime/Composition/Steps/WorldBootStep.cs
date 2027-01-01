// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Application.World;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Composition.Runtime;
using Carbon.Runtime.Lifecycle;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Loads the stored state of every world, then puts the developer's overrides on it.</summary>
internal static class WorldBootStep
{
    /// <summary>Loads the worlds and tells the mods that they have started.</summary>
    public static async Task LoadAsync(ServerSettings settings, ServerWorlds worlds, ServerCommunity community, ILogger logger)
    {
        await worlds.Directory.InitializeAllFromStoreAsync().ConfigureAwait(false);
        if (settings.Launch.Singleplayer is not null)
        {
            await worlds.OwnerEnd.ReconcileAsync().ConfigureAwait(false);
        }

        // After the load: a debug start hour is put on the day that was kept (ADR-200 D4).
        if (settings.Launch.Debug.IsActive)
        {
            string applied = ApplyDebugOverrides(worlds.Directory, settings.Launch.Debug);
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("DEBUG world overrides active ({Overrides}); never use this host build in production.", applied);
            }
        }

        HostModdingComposition.EmitWorldStarted(community.Modding, worlds.Directory);
    }

    /// <summary>Puts the developer's overrides on the worlds; a world, biome or place nobody has is a refused start.</summary>
    /// <exception cref="RefusedStartException">The overrides name something the worlds do not have.</exception>
    internal static string ApplyDebugOverrides(WorldDirectory worlds, WorldDebugOverrides overrides)
    {
        try
        {
            return worlds.ApplyDebugOverrides(overrides);
        }
        catch (ArgumentException refused)
        {
            throw new RefusedStartException(refused.Message.Replace($" (Parameter '{refused.ParamName}')", string.Empty, StringComparison.Ordinal), refused);
        }
    }
}
