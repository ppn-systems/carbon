// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Hosting;
using Carbon.Combat;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Players;

/// <summary>
/// A player who quits in combat stays in the world for a while (ADR-124 D5-D8), registered under an id no connection
/// has, so nothing is sent to them and no request reaches them. Called only under the world lock.
/// </summary>
internal sealed class LingerService(
    PlayerRegistry players,
    LingerDetach detach,
    PlayerDepartureService departure,
    bool lingers,
    ushort tickRate,
    IWorldClock clock)
{
    private readonly List<ulong> _leaving = [];
    private bool _closed;

    /// <summary>Gets whether quitting now would leave the player in the world.</summary>
    public bool WouldStay(PlayerState state) =>
        lingers && !_closed && !state.MustLeaveAtOnce && !state.IsLingering && !state.IsDead && !state.IsSpectator && state.Bout is null &&
        this.IsFighting(state);

    /// <summary>Gets whether a fight holds the player: none holds the dead or one past harm.</summary>
    public bool IsFighting(PlayerState state) =>
        !state.IsDead && !state.IsCreative && !state.IsGodMode && state.IsInCombat(clock.CurrentTick, tickRate);

    /// <summary>Keeps the player of <paramref name="connectionId"/> in the world, when a fight holds them there.</summary>
    public bool TryStayLocked(ulong connectionId)
    {
        if (!players.TryGetByConnection(connectionId, out PlayerState? state) || !this.WouldStay(state))
        {
            return false;
        }

        // Connection ids come nowhere near the top of the range.
        ulong lingerId = ulong.MaxValue - state.Session.PlayerNetworkId;
        detach.DetachLocked(state, connectionId, lingerId);
        state.LingerUntilTick = clock.CurrentTick + SimulationTicks.Whole(FairFightRules.LingerSeconds, tickRate);
        this.Rebind(state, lingerId);
        return true;
    }

    /// <summary>Puts the lingering player back under a connection.</summary>
    public void ResumeLocked(PlayerState state, ulong connectionId)
    {
        state.LingerUntilTick = 0UL;
        this.Rebind(state, connectionId);
    }

    /// <summary>Gets the lingering player of <paramref name="characterId"/>, or <see langword="null"/>.</summary>
    public PlayerState? Find(Guid characterId)
    {
        PlayerState? found = players.FindByCharacter(characterId);
        return found is { IsLingering: true } ? found : null;
    }

    /// <summary>Gets whether another character of the account still lingers.</summary>
    public bool HoldsAnother(Guid accountId, Guid characterId)
    {
        foreach (PlayerState state in players.Everyone.Values)
        {
            if (state.IsLingering && state.SourceCharacter.AccountId == accountId && state.SourceCharacter.Id != characterId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Removes those whose time is up, and those who died (the save holds them dead).</summary>
    public void StepLocked()
    {
        ulong now = clock.CurrentTick;
        foreach (KeyValuePair<ulong, PlayerState> pair in players.Everyone)
        {
            if (pair.Value.IsLingering && (pair.Value.IsDead || now >= pair.Value.LingerUntilTick))
            {
                _leaving.Add(pair.Key);
            }
        }

        this.RemoveLeaving();
    }

    /// <summary>The account was kicked or banned: its characters leave now, or as soon as their connections close.</summary>
    public void ExpelLocked(Guid accountId)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players.Everyone)
        {
            if (pair.Value.SourceCharacter.AccountId != accountId)
            {
                continue;
            }

            pair.Value.MustLeaveAtOnce = true;
            if (pair.Value.IsLingering)
            {
                _leaving.Add(pair.Key);
            }
        }

        this.RemoveLeaving();
    }

    /// <summary>The server stops: everyone lingering leaves, and nobody starts to.</summary>
    public void CloseLocked()
    {
        _closed = true;
        foreach (KeyValuePair<ulong, PlayerState> pair in players.Everyone)
        {
            if (pair.Value.IsLingering)
            {
                _leaving.Add(pair.Key);
            }
        }

        this.RemoveLeaving();
    }

    private void Rebind(PlayerState state, ulong connectionId)
    {
        _ = players.TryRemove(state.Session.ConnectionId, out _);
        state.Session = state.Session with { ConnectionId = connectionId };
        players.Add(state);
    }

    private void RemoveLeaving()
    {
        for (int i = 0; i < _leaving.Count; i++)
        {
            _ = departure.RemoveLocked(_leaving[i]);
        }

        _leaving.Clear();
    }
}
