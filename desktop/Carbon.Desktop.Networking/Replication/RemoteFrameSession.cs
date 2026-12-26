// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
    private readonly FramePictures _pictures;

    /// <summary>Initializes the feature.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar, whom villagers look at and whose pet settles.</param>
    /// <param name="action">The player's pose.</param>
    /// <param name="pictures">The pictures, stale while anybody is or was shown.</param>
    public RemoteFrameSession(ReplicatedWorld world, LocalAvatar avatar, LocalActionState action, FramePictures pictures)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        _pictures = pictures ?? throw new ArgumentNullException(nameof(pictures));
    }

    /// <summary>Advances the others by one frame.</summary>
    /// <param name="fdt">Frame delta in seconds.</param>
    public void Advance(float fdt)
    {
        lock (_world.Gate)
        {
            this.AdvanceLocked(fdt);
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

    /// <summary>Advances the others under the world lock and marks the pictures stale when any is shown.</summary>
    public void AdvanceLocked(float fdt)
    {
        _world.Entities.Advance(fdt);
        _attention.Advance(fdt, _world.Entities, _avatar.IsReady ? _avatar.PositionLocked : null);
        _settling.Advance(fdt, _world.Entities, _avatar.IsReady ? (_avatar.PositionLocked, _action.Facing) : null, _world.ChunkWorld);

        foreach (RemoteEntityState figure in _world.Entities)
        {
            figure.Advance(fdt);
        }

        if (_world.Entities.Count > 0 || _pictures.ShownCountLocked > 0)
        {
            _world.Entities.Changed();
        }
    }
}
