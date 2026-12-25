// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Entities;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Acts;

/// <summary>
/// Tells the others what a player does (ADR-135): it is told the player, the act and the place, and stages one message
/// in the tick's outbound buffer for those who know the player. It grants and blocks nothing. Called only under the world
/// lock; the tick allocates nothing here.
/// </summary>
internal sealed class PlayerActs
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldClock _clock;
    private readonly Action<ulong, List<ulong>> _collectKnowers;
    private readonly float _tileSize;
    private readonly int _tickRate;
    private readonly List<ulong> _knowers = new(64);

    /// <summary>Initializes a new instance of the <see cref="PlayerActs"/> class.</summary>
    public PlayerActs(
        PlayerRegistry players,
        WorldSimulation simulation,
        OutboundTickBuffer outbound,
        IWorldClock clock,
        float tileSize,
        int tickRate,
        Action<ulong, List<ulong>> collectKnowers)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _collectKnowers = collectKnowers ?? throw new ArgumentNullException(nameof(collectKnowers));
        _tileSize = tileSize;
        _tickRate = tickRate;
    }

    /// <summary>Gets the item in the hand of the connection's player, 0 for none.</summary>
    public ushort HeldItem(ulong connectionId) =>
        _players.TryGetByConnection(connectionId, out PlayerState? state) ? HeldItem(state) : (ushort)0;

    /// <summary>Tells what a command that succeeded is seen as, if anything.</summary>
    public void TellCommand(in WorldCommand command, ushort heldItemId)
    {
        CommandAct row = PlayerActTable.Of(in command);
        if (row.Act == PlayerAct.None ||
            !_players.TryGetByConnection(command.ConnectionId, out PlayerState? state) ||
            !_simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        Vector2 aim = row.Place switch
        {
            ActPlace.Tile => this.CentreOf(command.TileX, command.TileY),
            ActPlace.FirstTile when command.Payload is (int X, int Y)[] tiles && tiles.Length > 0 => this.CentreOf(tiles[0].X, tiles[0].Y),
            ActPlace.Self or ActPlace.FirstTile or _ => _simulation.Entities.GetTransform(state.Entity).Position,
        };
        this.Tell(state, row.Act, aim, heldItemId);
    }

    /// <summary>Tells an act that changed nothing in the hand: an opening of a window.</summary>
    public void TellCommand(in WorldCommand command) => this.TellCommand(in command, this.HeldItem(command.ConnectionId));

    /// <summary>Tells the opening of a window whose commands have a queue of their own.</summary>
    public void TellOpening(WorldCommandKind kind, ulong connectionId, int tileX, int tileY)
    {
        CommandAct row = PlayerActTable.Of(kind);
        if (row.Act != PlayerAct.None &&
            _players.TryGetByConnection(connectionId, out PlayerState? state) &&
            _simulation.Entities.HasTransform(state.Entity))
        {
            this.Tell(state, row.Act, this.CentreOf(tileX, tileY), HeldItem(state));
        }
    }

    /// <summary>Tells that <paramref name="state"/> does <paramref name="act"/> towards <paramref name="aim"/>.</summary>
    public void Tell(PlayerState state, PlayerAct act, Vector2 aim, ushort heldItemId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ulong tick = _clock.CurrentTick;
        if (act == PlayerAct.None || !state.LastAct.Allows(act, tick))
        {
            return;
        }

        state.LastAct = new PlayerActMemory(act, tick, tick + (ulong)MathF.Ceiling(PlayerActDurations.Seconds(act) * _tickRate));
        ulong networkId = state.Session.PlayerNetworkId;
        _collectKnowers(networkId, _knowers);
        _ = _knowers.Remove(state.Session.ConnectionId);
        if (_knowers.Count == 0)
        {
            return;
        }

        OutboundBatch pending = _outbound.Pending;
        int offset = pending.Recipients.Count;
        pending.Recipients.AddRange(CollectionsMarshal.AsSpan(_knowers));
        pending.PlayerActs.Add(new OutboundPlayerAct(offset, _knowers.Count, networkId, act, heldItemId, aim.X, aim.Y));
    }

    private static ushort HeldItem(PlayerState state)
    {
        byte slot = state.Session.SelectedHotbarSlot;
        return slot < state.Inventory.Capacity ? (ushort)state.Inventory.GetSlot(slot).ItemId : (ushort)0;
    }

    private Vector2 CentreOf(int tileX, int tileY) => new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
}
