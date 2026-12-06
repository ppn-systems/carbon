// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction;

/// <summary>
/// Shared building and door access between characters (ADR-046 D3): grants and revokes by character name, and hands
/// every change to the persistence flusher (ADR-046 D6). Never takes a lock; call the <c>*Locked</c> members under the
/// world lock.
/// </summary>
internal sealed class BuildPermissionBook
{
    private readonly BuildPermissionTable _table;
    private readonly WorldPersistenceFlusher _flusher;

    public BuildPermissionBook(BuildPermissionTable table, WorldPersistenceFlusher flusher)
    {
        _table = table ?? throw new ArgumentNullException(nameof(table));
        _flusher = flusher ?? throw new ArgumentNullException(nameof(flusher));
    }

    /// <summary>Loads persisted grants on world startup. Call under the world lock.</summary>
    public void LoadLocked(IReadOnlyList<(ulong OwnerId, ulong GuestId)> grants)
    {
        ArgumentNullException.ThrowIfNull(grants);
        for (int i = 0; i < grants.Count; i++)
        {
            _table.Grant(grants[i].OwnerId, grants[i].GuestId);
        }
    }

    /// <summary>
    /// Grants or revokes access from the living player on <paramref name="connectionId"/> to the online character named
    /// <paramref name="targetCharacterName"/> (case-insensitive). Call under the world lock.
    /// </summary>
    public OpStatus UpdateLocked(PlayerRegistry players, ulong connectionId, string targetCharacterName, bool allow)
    {
        ArgumentNullException.ThrowIfNull(players);
        if (!players.TryGetByConnection(connectionId, out PlayerState? ownerState) ||
            ownerState.IsDead)
        {
            return OpStatus.Forbidden;
        }

        PlayerState? guestState = null;
        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            if (string.Equals(kvp.Value.SourceCharacter.Name, targetCharacterName, StringComparison.OrdinalIgnoreCase))
            {
                guestState = kvp.Value;
                break;
            }
        }

        if (guestState is null)
        {
            return OpStatus.NotFound;
        }

        if (guestState.SourceCharacter.Id == ownerState.SourceCharacter.Id)
        {
            return OpStatus.Invalid;
        }

        ulong ownerId = ConstructionService.OwnerIdOf(ownerState.SourceCharacter.Id);
        ulong guestId = ConstructionService.OwnerIdOf(guestState.SourceCharacter.Id);
        if (allow)
        {
            _table.Grant(ownerId, guestId);
        }
        else
        {
            _ = _table.Revoke(ownerId, guestId);
        }

        _flusher.QueuePermissionWrite(ownerId, guestId, allow);
        return OpStatus.Ok;
    }
}
