// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Application.World;
using Carbon.Host.Lifecycle;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition;

/// <summary>Loads the stored state of every world, with the developer's overrides on it.</summary>
internal static class WorldBootStep
{
    /// <summary>Loads the worlds and tells the mods that they have started.</summary>
    public static async Task LoadAsync(HostSettings settings, HostWorlds worlds, HostCommunity community, ILogger logger)
    {
        if (settings.Launch.Debug.IsActive)
        {
            string applied = ApplyDebugOverrides(worlds.Directory, settings.Launch.Debug);
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("DEBUG world overrides active ({Overrides}); never use this host build in production.", applied);
            }
        }

        await worlds.Directory.InitializeAllFromStoreAsync().ConfigureAwait(false);
        if (settings.Launch.Singleplayer is not null)
        {
            await worlds.OwnerEnd.ReconcileAsync().ConfigureAwait(false);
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
