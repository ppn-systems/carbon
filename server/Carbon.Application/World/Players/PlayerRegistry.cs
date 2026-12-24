// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>
/// The players in the world, by connection and by network id (audit SOLID-1, DOM-3). Only touched under the world lock.
/// </summary>
internal sealed class PlayerRegistry
{
    private readonly Dictionary<ulong, PlayerState> _byConnection = new();
    private readonly Dictionary<ulong, ulong> _connectionByNetworkId = new();

    /// <summary>Gets the number of active players in the world.</summary>
    public int Count => _byConnection.Count;

    /// <summary>Gets a zero-allocation collection view of active players.</summary>
    public Dictionary<ulong, PlayerState>.ValueCollection Values => _byConnection.Values;

    /// <summary>Gets a zero-allocation collection view of active connection ids.</summary>
    public Dictionary<ulong, PlayerState>.KeyCollection ConnectionIds => _byConnection.Keys;

    /// <summary>Returns a zero-allocation struct enumerator over <c>(connectionId, state)</c> entries.</summary>
    public Dictionary<ulong, PlayerState>.Enumerator GetEnumerator() => _byConnection.GetEnumerator();

    /// <summary>Gets whether <paramref name="connectionId"/> currently has a registered player.</summary>
    public bool ContainsConnection(ulong connectionId) => _byConnection.ContainsKey(connectionId);

    /// <summary>Gets the player in this world whose character is <paramref name="characterId"/>, or <c>null</c>.</summary>
    public PlayerState? FindByCharacter(Guid characterId)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in this)
        {
            if (pair.Value.SourceCharacter.Id == characterId)
            {
                return pair.Value;
            }
        }

        return null;
    }

    /// <summary>Gets the player registered on <paramref name="connectionId"/>.</summary>
    public bool TryGetByConnection(ulong connectionId, [NotNullWhen(true)] out PlayerState? state) =>
        _byConnection.TryGetValue(connectionId, out state);

    /// <summary>Registers or replaces the player for its connection and keeps network-id lookup in sync.</summary>
    public void Add(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ulong connectionId = state.Session.ConnectionId;
        if (_byConnection.TryGetValue(connectionId, out PlayerState? existing) &&
            existing.Session.PlayerNetworkId != state.Session.PlayerNetworkId)
        {
            _ = _connectionByNetworkId.Remove(existing.Session.PlayerNetworkId);
        }

        _byConnection[connectionId] = state;
        _connectionByNetworkId[state.Session.PlayerNetworkId] = connectionId;
    }

    /// <summary>Removes the player for <paramref name="connectionId"/> and clears its network-id mapping.</summary>
    public bool TryRemove(ulong connectionId, [NotNullWhen(true)] out PlayerState? state)
    {
        if (!_byConnection.Remove(connectionId, out state))
        {
            return false;
        }

        _ = _connectionByNetworkId.Remove(state.Session.PlayerNetworkId);
        return true;
    }

    /// <summary>Gets the player whose entity has <paramref name="networkId"/>.</summary>
    public bool TryGetByNetworkId(ulong networkId, [NotNullWhen(true)] out PlayerState? state)
    {
        if (_connectionByNetworkId.TryGetValue(networkId, out ulong connectionId) &&
            _byConnection.TryGetValue(connectionId, out state))
        {
            return true;
        }

        state = null;
        return false;
    }

    /// <summary>Gets the player network id of character <paramref name="characterId"/> while it is in the world, else 0.</summary>
    public ulong GetNetworkIdOfCharacter(Guid characterId)
    {
        foreach (PlayerState state in _byConnection.Values)
        {
            if (state.Session.CharacterId == characterId)
            {
                return state.Session.PlayerNetworkId;
            }
        }

        return 0UL;
    }

    /// <summary>Gets the player controlling <paramref name="entity"/>.</summary>
    public bool TryGetByEntity(WorldSimulation simulation, Entity entity, [NotNullWhen(true)] out PlayerState? state)
    {
        if (simulation.TryGetNetworkIdentity(entity, out NetworkIdentity identity) &&
            this.TryGetByNetworkId(identity.NetworkId, out state) &&
            state.Entity == entity)
        {
            return true;
        }

        state = null;
        return false;
    }
}
