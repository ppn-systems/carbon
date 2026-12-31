// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Companions;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Player;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Moves the others on by a frame: the deaths, then the villagers, the pets and the figures, and the own way into and out
/// of bed. It takes no packet.
/// </summary>
internal sealed class RemoteFrameSession : SessionFeature
{
    private readonly VillagerAttention _attention = new();
    private readonly PetSettling _settling = new();
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalActionState _action;

    private readonly LocalPlayerState _local;

    /// <summary>Gets or sets whether motion is reduced.</summary>
    public bool Still { get; set; }

    /// <summary>Initializes the feature.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar, whom villagers look at and whose pet settles.</param>
    /// <param name="action">The player's pose.</param>
    /// <param name="local">The local player, whose rest moves on too.</param>
    public RemoteFrameSession(ReplicatedWorld world, LocalAvatar avatar, LocalActionState action, LocalPlayerState local)
    {
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _action = action ?? throw new ArgumentNullException(nameof(action));
    }

    /// <summary>Advances the others by one frame.</summary>
    /// <param name="fdt">Frame delta in seconds.</param>
    /// <param name="pets">What the server last told of the player's own pet.</param>
    public void Advance(float fdt, PetView pets)
    {
        lock (_world.Gate)
        {
            this.AdvanceLocked(fdt, pets);
        }
    }

    /// <summary>Holds every arrival to the frames of a capture: each call is <paramref name="step"/> seconds of it.</summary>
    public void HoldArrivals(float step)
    {
        lock (_world.Gate)
        {
            foreach (RemoteEntityState figure in _world.Entities)
            {
                figure.Arrival.Hold(step);
            }
        }
    }

    /// <summary>Advances the others under the world lock and marks the pictures stale when anybody is here.</summary>
    public void AdvanceLocked(float fdt, PetView pets)
    {
        _world.Entities.Advance(fdt);
        _attention.Advance(fdt, _world.Entities, _avatar.IsReady ? _avatar.PositionLocked : null);
        _settling.Advance(fdt, _world.Entities, _avatar.IsReady ? (_avatar.PositionLocked, _action.Facing) : null, _world.ChunkWorld, pets);

        foreach (RemoteEntityState figure in _world.Entities)
        {
            figure.Advance(fdt, this.Still);
        }

        _local.Rest.Advance(fdt, _avatar.IsReady && this.IsWalkingLocked(), this.Still);
        _local.Needs.RestPicture = _local.Rest.IsIdle ? default : _local.Rest.Picture(_world.ChunkWorld, _avatar.PositionLocked);

        if (_world.Entities.Count > 0)
        {
            _world.Entities.Changed();
        }
    }

    private bool IsWalkingLocked() =>
        _world.Simulation is { } simulation && simulation.Entities.IsAlive(_avatar.Entity) && simulation.Entities.HasVelocity(_avatar.Entity) &&
        ActorGait.IsDrawnWalking(simulation.Entities.GetVelocity(_avatar.Entity).Linear);
}
