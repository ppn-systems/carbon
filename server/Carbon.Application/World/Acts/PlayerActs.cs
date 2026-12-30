// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Application.World.Acts;

/// <summary>
/// Tells the others what a player does (ADR-135): it is told the player, the act and the place, and stages one message
/// in the tick's outbound buffer for those who know the player. It grants and blocks nothing. Called only under the world
/// lock; the tick allocates nothing here.
/// </summary>
internal sealed class PlayerActs
{
    private readonly PlayerRegistry _players;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldClock _clock;
    private readonly Onlookers _onlookers;
    private readonly int _tickRate;

    /// <summary>Initializes a new instance of the <see cref="PlayerActs"/> class.</summary>
    public PlayerActs(
        PlayerRegistry players,
        OutboundTickBuffer outbound,
        IWorldClock clock,
        int tickRate,
        Onlookers onlookers)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _onlookers = onlookers ?? throw new ArgumentNullException(nameof(onlookers));
        _tickRate = tickRate;
    }

    /// <summary>Gets the item in the hand of the connection's player, 0 for none.</summary>
    public ushort HeldItem(ulong connectionId) =>
        _players.TryGetByConnection(connectionId, out PlayerState? state) ? HeldItem(state) : (ushort)0;

    /// <summary>Tells that <paramref name="state"/> does <paramref name="act"/> towards <paramref name="aim"/>.</summary>
    public void Tell(PlayerState state, PlayerAct act, Vector2 aim, ushort heldItemId)
    {
        ArgumentNullException.ThrowIfNull(state);
        // ADR-187 D2: work breaks a journey being prepared, also when the others are not told again.
        if (state.Journey is { } journey && IsWork(act))
        {
            journey.Acted = true;
        }

        ulong tick = _clock.CurrentTick;
        if (act == PlayerAct.None || !state.LastAct.Allows(act, tick))
        {
            return;
        }

        state.LastAct = new PlayerActMemory(act, tick, tick + (ulong)MathF.Ceiling(PlayerActDurations.Seconds(act) * _tickRate));
        if (_onlookers.TryStageLocked(state, out int offset, out int count))
        {
            _outbound.Pending.PlayerActs.Add(new OutboundPlayerAct(offset, count, state.Session.PlayerNetworkId, act, heldItemId, aim.X, aim.Y));
        }
    }

    private static bool IsWork(PlayerAct act) =>
        act is PlayerAct.Swing or PlayerAct.Hammer or PlayerAct.Fell or PlayerAct.Dig or PlayerAct.Sow or PlayerAct.Pour or PlayerAct.Till;

    private static ushort HeldItem(PlayerState state)
    {
        byte slot = state.Session.SelectedHotbarSlot;
        return slot < state.Inventory.Capacity ? (ushort)state.Inventory.GetSlot(slot).ItemId : (ushort)0;
    }
}
