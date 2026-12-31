// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Application.World.Construction.Permissions;
using Carbon.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

/// <summary>The build rights of whoever plays in any world: the rights are the server's, so the friend and the plots may be elsewhere.</summary>
internal sealed class SharedBuildRights(
    Func<ulong, BuildRightsRequests> rightsOf, IReadOnlyList<BuildRightsRequests> everyWorld, WorldTickQueue onTick, ILogger? logger)
    : IWorldBuildRightsService
{
    /// <inheritdoc/>
    public async ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(ulong connectionId, string targetCharacterName, bool allow)
    {
        ArgumentNullException.ThrowIfNull(targetCharacterName);
        BuildRightsRequests current = rightsOf(connectionId);
        WorldMutationOutcome outcome = this.TryFindElsewhere(current, targetCharacterName, out Guid guest)
            ? new WorldMutationOutcome(await onTick.RunAsync(() => current.TryShare(connectionId, guest, allow)).ConfigureAwait(false), 0)
            : await current.SubmitBuildPermissionUpdateAsync(connectionId, targetCharacterName, allow).ConfigureAwait(false);

        // The rights are the server's: the plots of another world follow them too (ADR-125 D2).
        if (outcome.Status == OpStatus.Ok)
        {
            _ = onTick.RunAsync(() => this.RefreshEverySprinkler(current));
        }

        return outcome;
    }

    // Each world's lock is taken on its own.
    private bool TryFindElsewhere(BuildRightsRequests current, string name, out Guid characterId)
    {
        characterId = Guid.Empty;
        if (current.TryFindCharacter(name, out _))
        {
            return false;
        }

        for (int i = 0; i < everyWorld.Count; i++)
        {
            if (everyWorld[i].TryFindCharacter(name, out characterId))
            {
                return true;
            }
        }

        return false;
    }

    // The world that made the change has refreshed its own. Nobody waits for this, so a failure is logged here.
    private OpStatus RefreshEverySprinkler(BuildRightsRequests changed)
    {
        try
        {
            for (int i = 0; i < everyWorld.Count; i++)
            {
                if (!ReferenceEquals(everyWorld[i], changed))
                {
                    everyWorld[i].RefreshSprinklers(OpStatus.Ok);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger?.LogError(ex, "Refreshing sprinklers after a change of build rights failed.");
            return OpStatus.Conflict;
        }

        return OpStatus.Ok;
    }
}
