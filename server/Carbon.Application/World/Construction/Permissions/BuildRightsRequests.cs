// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Construction.Permissions;

/// <summary>Who may build on a player's land in one world; the sprinklers follow each change.</summary>
internal sealed class BuildRightsRequests(
    Lock gate,
    PlayerRegistry players,
    BuildPermissionBook book,
    FarmFields? fields,
    WorldCommandQueue commands) : IWorldBuildRightsService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.UpdateBuildPermission];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(ulong connectionId, string targetCharacterName, bool allow)
    {
        ArgumentNullException.ThrowIfNull(targetCharacterName);
        return commands.SubmitPayloadFlagAsync(WorldCommandKind.UpdateBuildPermission, connectionId, targetCharacterName, allow);
    }

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => command.Payload is string name
        ? new(this.TryUpdate(command.ConnectionId, name, command.Arg0 != 0), 0)
        : new(OpStatus.Invalid, 0);

    /// <summary>Gives or takes the right of the character of that name, known to this world.</summary>
    public OpStatus TryUpdate(ulong connectionId, string targetCharacterName, bool allow)
    {
        if (string.IsNullOrWhiteSpace(targetCharacterName))
        {
            return OpStatus.Invalid;
        }

        OpStatus status;
        lock (gate)
        {
            status = book.UpdateLocked(players, connectionId, targetCharacterName, allow);
        }

        this.RefreshSprinklers(status);
        return status;
    }

    /// <summary>The same for a character found in another world.</summary>
    public OpStatus TryShare(ulong connectionId, Guid guestCharacterId, bool allow)
    {
        OpStatus status;
        lock (gate)
        {
            status = book.UpdateLocked(players, connectionId, guestCharacterId, allow);
        }

        this.RefreshSprinklers(status);
        return status;
    }

    /// <summary>Gets whether this world knows a character of the name. Takes the world lock.</summary>
    public bool TryFindCharacter(string name, out Guid characterId)
    {
        lock (gate)
        {
            return BuildPermissionBook.TryFindLocked(players, name, out characterId);
        }
    }

    /// <summary>Loads persisted shared build and door rows on world startup (ADR-046 D3).</summary>
    public void Load(IReadOnlyList<(ulong OwnerId, ulong GuestId)> grants)
    {
        ArgumentNullException.ThrowIfNull(grants);
        lock (gate)
        {
            book.LoadLocked(grants);
        }
    }

    /// <summary>Lays the sprinklers out again after the rights changed; takes the world lock.</summary>
    public void RefreshSprinklers(OpStatus status)
    {
        if (status != OpStatus.Ok)
        {
            return;
        }

        lock (gate)
        {
            fields?.Shelter.RefreshSprinklers();
        }
    }
}
