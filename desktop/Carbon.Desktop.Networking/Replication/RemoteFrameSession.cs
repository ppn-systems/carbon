// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Moves the others on by a frame: the deaths, then the villagers, the pets and the figures. It takes no packet.
/// </summary>
internal sealed class RemoteFrameSession : SessionFeature
{
    private readonly VillagerAttention _attention = new();
    private readonly PetSettling _settling = new();
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalActionState _action;

    /// <summary>Initializes the feature.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar, whom villagers look at and whose pet settles.</param>
    /// <param name="action">The player's pose.</param>
    public RemoteFrameSession(ReplicatedWorld world, LocalAvatar avatar, LocalActionState action)
    {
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
            figure.Advance(fdt);
        }

        if (_world.Entities.Count > 0)
        {
            _world.Entities.Changed();
        }
    }
}
