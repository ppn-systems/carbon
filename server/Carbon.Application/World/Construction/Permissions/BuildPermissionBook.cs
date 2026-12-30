// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction.Permissions;

/// <summary>
/// Shared building and door access between characters (ADR-046 D3): grants and revokes by character name in the server's
/// <see cref="BuildRights"/>. Never takes a lock; call the <c>*Locked</c> members under the
/// world lock.
/// </summary>
internal sealed class BuildPermissionBook
{
    private readonly BuildRights _rights;

    public BuildPermissionBook(BuildRights rights) => _rights = rights ?? throw new ArgumentNullException(nameof(rights));

    /// <summary>Loads persisted grants on world startup. Call under the world lock.</summary>
    public void LoadLocked(IReadOnlyList<(ulong OwnerId, ulong GuestId)> grants)
    {
        ArgumentNullException.ThrowIfNull(grants);
        for (int i = 0; i < grants.Count; i++)
        {
            _rights.Table.Grant(grants[i].OwnerId, grants[i].GuestId);
        }
    }

    /// <summary>
    /// Grants or revokes access from the living player on <paramref name="connectionId"/> to the online character named
    /// <paramref name="targetCharacterName"/> (case-insensitive). Call under the world lock.
    /// </summary>
    public OpStatus UpdateLocked(PlayerRegistry players, ulong connectionId, string targetCharacterName, bool allow) =>
        TryFindLocked(players, targetCharacterName, out Guid guest)
            ? this.UpdateLocked(players, connectionId, guest, allow)
            : players.TryGetByConnection(connectionId, out PlayerState? owner) && !owner.IsDead
                ? OpStatus.NotFound
                : OpStatus.Forbidden;

    /// <summary>The same for a character the caller has already found, who may be in another world. Call under the world lock.</summary>
    public OpStatus UpdateLocked(PlayerRegistry players, ulong connectionId, Guid guestCharacterId, bool allow)
    {
        ArgumentNullException.ThrowIfNull(players);
        if (!players.TryGetByConnection(connectionId, out PlayerState? ownerState) ||
            ownerState.IsDead)
        {
            return OpStatus.Forbidden;
        }

        if (guestCharacterId == ownerState.SourceCharacter.Id)
        {
            return OpStatus.Invalid;
        }

        _rights.Set(
            StructureOwners.OwnerIdOf(ownerState.SourceCharacter.Id),
            StructureOwners.OwnerIdOf(guestCharacterId),
            allow);
        return OpStatus.Ok;
    }

    /// <summary>Finds a character in this world by name (case-insensitive). Call under the world lock.</summary>
    public static bool TryFindLocked(PlayerRegistry players, string name, out Guid characterId)
    {
        ArgumentNullException.ThrowIfNull(players);
        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            if (string.Equals(kvp.Value.SourceCharacter.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                characterId = kvp.Value.SourceCharacter.Id;
                return true;
            }
        }

        characterId = Guid.Empty;
        return false;
    }
}
