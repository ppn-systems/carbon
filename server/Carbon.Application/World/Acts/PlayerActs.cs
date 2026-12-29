// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Entities.Presence;
using Carbon.Maps.Data;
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
    private readonly Onlookers _onlookers;
    private readonly float _tileSize;
    private readonly int _tickRate;

    /// <summary>Initializes a new instance of the <see cref="PlayerActs"/> class.</summary>
    public PlayerActs(
        PlayerRegistry players,
        WorldSimulation simulation,
        OutboundTickBuffer outbound,
        IWorldClock clock,
        float tileSize,
        int tickRate,
        Onlookers onlookers)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _onlookers = onlookers ?? throw new ArgumentNullException(nameof(onlookers));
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

    private Vector2 CentreOf(int tileX, int tileY) => TileSpace.Middle(tileX, tileY, _tileSize);
}
