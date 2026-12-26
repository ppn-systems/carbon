// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Maps.Building.Structures;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Construction;

/// <summary>The tick of the doors that open and close by themselves around the living players. Call under the world lock.</summary>
internal sealed class DoorRound
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly AutoDoors _automatic;
    private readonly TileOccupancy _occupancy;
    private readonly GroundLootBook _groundLoot;
    private readonly float _tileSize;
    private readonly List<DoorActor> _actors = new(8);
    private readonly Func<int, int, bool> _isTileBlocked;
    private readonly Func<int, int, bool> _isHostileNear;
    private readonly Action<int, int> _onMoved;

    public DoorRound(
        PlayerRegistry players,
        WorldSimulation simulation,
        AutoDoors automatic,
        TileOccupancy occupancy,
        GroundLootBook groundLoot,
        PieceChanges changes,
        float tileSize)
    {
        _players = players;
        _simulation = simulation;
        _automatic = automatic;
        _occupancy = occupancy;
        _groundLoot = groundLoot;
        _tileSize = tileSize;

        // Cached once: a method-group conversion per tick would allocate a delegate on the hot path.
        _isTileBlocked = this.IsTileBlocked;
        _isHostileNear = occupancy.IsHostileNearDoor;
        _onMoved = changes.DoorMoved;
    }

    public void Step()
    {
        _actors.Clear();
        float invTile = 1f / _tileSize;
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (state.IsDead || !_simulation.Entities.IsAlive(state.Entity) || !_simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
            _actors.Add(new DoorActor(
                StructureOwners.OwnerIdOf(state.SourceCharacter.Id),
                (int)MathF.Floor(pos.X * invTile),
                (int)MathF.Floor(pos.Y * invTile),
                pos.X,
                pos.Y));
        }

        _automatic.StepTick(CollectionsMarshal.AsSpan(_actors), _isTileBlocked, _onMoved, _isHostileNear);
    }

    private bool IsTileBlocked(int tileX, int tileY) =>
        _occupancy.IsFriendlyEntityOnTile(tileX, tileY) || _groundLoot.HasLootAtTile(tileX, tileY, _tileSize);
}
