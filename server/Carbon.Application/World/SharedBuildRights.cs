// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Carbon.Application.World;

/// <summary>The build rights of whoever plays in any world: the rights are the server's, so the friend and the plots may be elsewhere.</summary>
internal sealed class SharedBuildRights(WorldSessions sessions, IReadOnlyList<AuthoritativeWorld> worlds, WorldTickQueue onTick, ILogger? logger) : IWorldBuildRightsService
{
    /// <inheritdoc/>
    public async ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(ulong connectionId, string targetCharacterName, bool allow)
    {
        ArgumentNullException.ThrowIfNull(targetCharacterName);
        AuthoritativeWorld current = sessions.WorldOf(connectionId);
        Construction.BuildRightsRequests rights = current.Features.BuildRightsRequests;
        WorldMutationOutcome outcome = this.TryFindElsewhere(current, targetCharacterName, out Guid guest)
            ? new WorldMutationOutcome(await onTick.RunAsync(() => rights.TryShare(connectionId, guest, allow)).ConfigureAwait(false), 0)
            : await rights.SubmitBuildPermissionUpdateAsync(connectionId, targetCharacterName, allow).ConfigureAwait(false);

        // The rights are the server's: the plots of another world follow them too (ADR-125 D2).
        if (outcome.Status == OpStatus.Ok)
        {
            _ = onTick.RunAsync(() => this.RefreshEverySprinkler(current));
        }

        return outcome;
    }

    // Each world's lock is taken on its own.
    private bool TryFindElsewhere(AuthoritativeWorld current, string name, out Guid characterId)
    {
        characterId = Guid.Empty;
        if (current.Features.BuildRightsRequests.TryFindCharacter(name, out _))
        {
            return false;
        }

        for (int i = 0; i < worlds.Count; i++)
        {
            if (worlds[i].Features.BuildRightsRequests.TryFindCharacter(name, out characterId))
            {
                return true;
            }
        }

        return false;
    }

    // The world that made the change has refreshed its own. Nobody waits for this, so a failure is logged here.
    private OpStatus RefreshEverySprinkler(AuthoritativeWorld changed)
    {
        try
        {
            for (int i = 0; i < worlds.Count; i++)
            {
                if (!ReferenceEquals(worlds[i], changed))
                {
                    worlds[i].Features.BuildRightsRequests.RefreshSprinklers(OpStatus.Ok);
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
