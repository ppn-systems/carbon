// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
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
    public WaterView LocalWater =>
        (_local.Traits & (CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying)) ==
        (CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying) || this.IsLocalAboard()
            ? default
            : _water.ViewAt(_world.ChunkWorld, this.LocalPlayerInterpolatedPosition);

    private void MakeLocalPlayerSwimmer()
    {
        if (_world.Simulation is not null && _world.Simulation.Entities.HasCollider(_avatar.Entity))
        {
            Collider2D collider = _world.Simulation.Entities.GetCollider(_avatar.Entity);
            _world.Simulation.Entities.SetCollider(_avatar.Entity, SwimmingColliders.AsSwimmer(collider));
        }
    }

    private void SyncLocalPlayerCreativePhysicsLocked()
    {
        if (_world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
        {
            return;
        }

        bool flying = ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) != 0) &&
                      ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeFlying) != 0);

        if (_world.Simulation.Entities.HasCollider(_avatar.Entity))
        {
            Collider2D baseCol = _world.Simulation.Entities.GetCollider(_avatar.Entity) with { Mask = uint.MaxValue };
            _world.Simulation.Entities.SetCollider(
                _avatar.Entity,
                flying ? CreativeColliders.AsNoClip(baseCol) : SwimmingColliders.AsSwimmer(baseCol));
        }

        JumpComponent jump = _world.Simulation.Entities.TryGetComponent(_avatar.Entity, out JumpComponent existingJump)
            ? existingJump
            : default;
        if (flying)
        {
            if (!jump.IsAirborne &&
                MathF.Abs(jump.VisualHeight - CreativeColliders.FlightVisualHeight) < 0.01f &&
                MathF.Abs(jump.PreviousVisualHeight - CreativeColliders.FlightVisualHeight) < 0.01f)
            {
                return;
            }

            float currentH = jump.IsAirborne && jump.DurationSeconds > 0f
                ? Carbon.Simulation.ECS.Systems.JumpSystem.EvaluateArcHeight(jump.ElapsedSeconds / jump.DurationSeconds, jump.PeakHeight)
                : jump.VisualHeight;
            jump.ElapsedSeconds = 0f;
            jump.PreviousElapsedSeconds = 0f;
            jump.DurationSeconds = 0f;
            jump.CooldownRemaining = 0f;
            jump.PreviousVisualHeight = MathF.Max(0f, currentH);
            jump.VisualHeight = CreativeColliders.FlightVisualHeight;
            _world.Simulation.Entities.SetComponent(_avatar.Entity, in jump);
        }
        else if (!jump.IsAirborne && (jump.VisualHeight != 0f || jump.PreviousVisualHeight != 0f))
        {
            jump.PreviousVisualHeight = jump.VisualHeight;
            jump.VisualHeight = 0f;
            _world.Simulation.Entities.SetComponent(_avatar.Entity, in jump);
        }
    }
}
