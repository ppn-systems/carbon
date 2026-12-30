// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Presence;
using Carbon.Maps.Data;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Commands;

/// <summary>Tells the others what a command is seen as (ADR-135). Call under the world lock.</summary>
internal sealed class CommandActs(PlayerActs acts, PlayerRegistry players, WorldSimulation simulation, float tileSize)
{
    /// <summary>Tells what a command that succeeded is seen as, if anything.</summary>
    public void TellCommand(in WorldCommand command, ushort heldItemId)
    {
        CommandAct row = PlayerActTable.Of(in command);
        if (row.Act == PlayerAct.None ||
            !players.TryGetByConnection(command.ConnectionId, out PlayerState? state) ||
            !simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        Vector2 aim = row.Place switch
        {
            ActPlace.Tile => this.CentreOf(command.TileX, command.TileY),
            ActPlace.FirstTile when command.Payload is (int X, int Y)[] tiles && tiles.Length > 0 => this.CentreOf(tiles[0].X, tiles[0].Y),
            ActPlace.Self or ActPlace.FirstTile or _ => simulation.Entities.GetTransform(state.Entity).Position,
        };
        acts.Tell(state, row.Act, aim, heldItemId);
    }

    /// <summary>Tells an act that changed nothing in the hand: an opening of a window.</summary>
    public void TellCommand(in WorldCommand command) => this.TellCommand(in command, acts.HeldItem(command.ConnectionId));

    /// <summary>Tells the opening of a window whose commands have a queue of their own.</summary>
    public void TellOpening(WorldCommandKind kind, ulong connectionId, int tileX, int tileY)
    {
        CommandAct row = PlayerActTable.Of(kind);
        if (row.Act != PlayerAct.None &&
            players.TryGetByConnection(connectionId, out PlayerState? state) &&
            simulation.Entities.HasTransform(state.Entity))
        {
            acts.Tell(state, row.Act, this.CentreOf(tileX, tileY), acts.HeldItem(state.Session.ConnectionId));
        }
    }

    private Vector2 CentreOf(int tileX, int tileY) => TileSpace.Middle(tileX, tileY, tileSize);
}
