// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Player;
using Carbon.Simulation.ECS.Components;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Swimming and diving on the client (ADR-032). The predicted local player collides like the server's player, so it
/// can enter deep water instead of being stopped at the shore and snapped forward by reconciliation. The underwater
/// view follows the predicted position; the oxygen comes from the server (<see cref="WaterSession"/>).
/// </summary>
public sealed partial class MultiplayerSession
{
    private readonly SyncedWaterRules _waterRules = new();
    private readonly WaterSession _water = new();

    /// <inheritdoc/>
    public WaterView LocalWater => _water.ViewAt(_world.ChunkWorld, this.LocalPlayerInterpolatedPosition);

    private void MakeLocalPlayerSwimmer()
    {
        if (_world.Simulation is not null && _world.Simulation.Entities.HasCollider(_localPlayer))
        {
            Collider2D collider = _world.Simulation.Entities.GetCollider(_localPlayer);
            _world.Simulation.Entities.SetCollider(_localPlayer, SwimmingColliders.AsSwimmer(collider));
        }
    }
}
