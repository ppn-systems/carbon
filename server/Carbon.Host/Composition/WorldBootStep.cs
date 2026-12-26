// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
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
            string applied = worlds.Directory.ApplyDebugOverrides(settings.Launch.Debug);
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("DEBUG world overrides active ({Overrides}); never use this host build in production.", applied);
            }
        }

        await worlds.Directory.InitializeAllFromStoreAsync().ConfigureAwait(false);
        HostModdingComposition.EmitWorldStarted(community.Modding, worlds.Directory);
    }
}
