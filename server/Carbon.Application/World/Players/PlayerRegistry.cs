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
    private readonly Dictionary<ulong, PlayerState> _living = new();
    private readonly Dictionary<ulong, PlayerState> _spectators = new();
    private readonly Dictionary<ulong, ulong> _connectionByNetworkId = new();

    /// <summary>Gets how many characters are in the world, those looking on included.</summary>
    public int Count => _byConnection.Count;

    /// <summary>Gets the living. One who only looks on is in <see cref="Everyone"/> and <see cref="Spectators"/> alone.</summary>
    public Dictionary<ulong, PlayerState>.ValueCollection Values => _living.Values;

    public Dictionary<ulong, PlayerState>.KeyCollection ConnectionIds => _living.Keys;

    /// <summary>Gets every character in the world: what is stored, sent or shown goes over these.</summary>
    public PlayerSet Everyone => new(_byConnection);

    /// <summary>Gets those whose life ended and who look on.</summary>
    public PlayerSet Spectators => new(_spectators);

    /// <summary>
    /// Goes over the living, so that what the world does to a player never reaches one who only looks on (ADR-202 D11).
    /// </summary>
    public Dictionary<ulong, PlayerState>.Enumerator GetEnumerator() => _living.GetEnumerator();

    /// <summary>Takes a character out of the living, also while they are being gone over.</summary>
    public void Withdraw(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ulong connectionId = state.Session.ConnectionId;
        if (_living.Remove(connectionId))
        {
            _spectators[connectionId] = state;
        }
    }

    /// <summary>Gets whether <paramref name="connectionId"/> currently has a registered player.</summary>
    public bool ContainsConnection(ulong connectionId) => _byConnection.ContainsKey(connectionId);

    /// <summary>Gets the player in this world whose character is <paramref name="characterId"/>, or <c>null</c>.</summary>
    public PlayerState? FindByCharacter(Guid characterId)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in _byConnection)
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
        _ = _living.Remove(connectionId);
        _ = _spectators.Remove(connectionId);
        (state.IsSpectator ? _spectators : _living)[connectionId] = state;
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
        _ = _living.Remove(connectionId);
        _ = _spectators.Remove(connectionId);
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
