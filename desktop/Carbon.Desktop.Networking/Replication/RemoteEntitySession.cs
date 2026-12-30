// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Movement;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>Who comes and goes, what they wear, where they are and what they fish: spawns, despawns, gear, deltas and casts.</summary>
internal sealed class RemoteEntitySession : SessionFeature
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly ServerClock _clock;
    private readonly PendingCorrection _correction;
    private readonly FramePictures _pictures;
    private readonly SpawnedFigures _spawned;

    /// <summary>Initializes the feature.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar.</param>
    /// <param name="local">The local player's stats, which the own spawn, gear and delta set.</param>
    /// <param name="clock">The server clock.</param>
    /// <param name="correction">The server's correction still to replay.</param>
    /// <param name="pictures">The pictures, for the last one of a figure that goes.</param>
    /// <param name="spawned">Makes the figure of a spawn.</param>
    public RemoteEntitySession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        ServerClock clock,
        PendingCorrection correction,
        FramePictures pictures,
        SpawnedFigures spawned)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _correction = correction ?? throw new ArgumentNullException(nameof(correction));
        _pictures = pictures ?? throw new ArgumentNullException(nameof(pictures));
        _spawned = spawned ?? throw new ArgumentNullException(nameof(spawned));
    }

    public void OnEntityEnteredViewEvent(EntityEnteredViewEvent pkt)
    {
        if (pkt.NetworkId == _avatar.NetworkId)
        {
            lock (_world.Gate)
            {
                _local.ApplyLocalSpawn(pkt);
            }

            return;
        }

        RemoteEntityState figure = _spawned.From(pkt);
        lock (_world.Gate)
        {
            _world.Entities.Came(figure, _clock.Time, _avatar.Position);
        }
    }

    public void OnEntityLeftViewEvent(EntityLeftViewEvent pkt)
    {
        lock (_world.Gate)
        {
            if (_world.Entities.Leave(pkt.NetworkId, out RemoteEntityState? gone))
            {
                RemoteEntityView view = _pictures.OfLocked(gone);
                _world.Entities.Departed(gone, in view);
            }
        }
    }

    public void OnEntityEquipmentChangedEvent(EntityEquipmentChangedEvent pkt)
    {
        lock (_world.Gate)
        {
            if (pkt.NetworkId == _avatar.NetworkId)
            {
                _local.Vitals.Power = HeroVitals.AtLeast(pkt.Power);
                if (pkt.MaxHealth > 0f)
                {
                    _local.Vitals.MaxHealth = MathF.Max(1f, pkt.MaxHealth);
                }

                return;
            }

            if (_world.Entities.TryGet(pkt.NetworkId, out RemoteEntityState? figure))
            {
                figure.ApplyEquipment(pkt);
                _world.Entities.Changed();
            }
        }
    }

    /// <summary>Takes how a player rests (ADR-206), the own hero included.</summary>
    public void OnRestChangedEvent(RestChangedEvent pkt)
    {
        lock (_world.Gate)
        {
            if (pkt.NetworkId == _avatar.NetworkId)
            {
                _local.Rest.Told(pkt);
            }
            else if (_world.Entities.TryGet(pkt.NetworkId, out RemoteEntityState? figure))
            {
                figure.Rest.Told(pkt);
                _world.Entities.Changed();
            }
        }
    }

    /// <summary>Takes what another player is seen to do with a line (ADR-153).</summary>
    public void OnAnglerSeenEvent(AnglerSeenEvent pkt)
    {
        lock (_world.Gate)
        {
            if (_world.Entities.TryGet(pkt.NetworkId, out RemoteEntityState? angler))
            {
                angler.SeeCast(pkt);
                _world.Entities.Changed();
            }
        }
    }

    public void OnEntityDeltaBatchEvent(EntityDeltaBatchEvent pkt)
    {
        double snapshotTime = pkt.ServerTick / (double)_clock.TickRate;
        lock (_world.Gate)
        {
            _clock.Advance(snapshotTime);
            // What the batch says of the own hero is refused like any row once a newer one was taken.
            bool newest = _correction.Set(pkt.ServerTick, pkt.LastProcessedClientTick, new Vector2(pkt.SelfPositionX, pkt.SelfPositionY));

            EntitySnapshotApplier.ApplyDeltaBatch(pkt, snapshotTime, _avatar.NetworkId, newest ? _local.Vitals : null, _world.Entities);
            _world.Entities.Changed();
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<EntityEnteredViewEvent>(this.OnEntityEnteredViewEvent));
        subscriptions.Add(tcp.On<EntityLeftViewEvent>(this.OnEntityLeftViewEvent));
        subscriptions.Add(tcp.On<EntityDeltaBatchEvent>(this.OnEntityDeltaBatchEvent));
        subscriptions.Add(tcp.On<EntityEquipmentChangedEvent>(this.OnEntityEquipmentChangedEvent));
        subscriptions.Add(tcp.On<AnglerSeenEvent>(this.OnAnglerSeenEvent));
        subscriptions.Add(tcp.On<RestChangedEvent>(this.OnRestChangedEvent));
    }

    /// <inheritdoc/>
    public override void SubscribeDatagrams(DatagramSession udp, CompositeSubscription subscriptions) =>
        subscriptions.Add(udp.On<EntityDeltaBatchEvent>(this.OnEntityDeltaBatchEvent));
}
