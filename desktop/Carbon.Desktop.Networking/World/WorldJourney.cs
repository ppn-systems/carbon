// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World;

/// <summary>The server's move of the hero to another world: taken at the packet, built in the frame.</summary>
/// <param name="world">The replicated world.</param>
/// <param name="avatar">The local avatar.</param>
/// <param name="clock">The server clock.</param>
/// <param name="zone">The zone's chunk world.</param>
/// <param name="partings">Who forgets when.</param>
internal sealed class WorldJourney(
    ReplicatedWorld world, LocalAvatar avatar, ServerClock clock, ZoneWorldSession zone, SessionPartings partings)
    : SessionFeature
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly ServerClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly ZoneWorldSession _zone = zone ?? throw new ArgumentNullException(nameof(zone));
    private readonly SessionPartings _partings = partings ?? throw new ArgumentNullException(nameof(partings));

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<WorldZoneTransferredEvent>(this.OnWorldZoneTransferredEvent));

    /// <summary>Parts from the world being left and queues the move to the next one; runs on the network thread.</summary>
    public void OnWorldZoneTransferredEvent(WorldZoneTransferredEvent transfer)
    {
        Departure journey = new(Partings.Journey, transfer.WorldId);
        _partings.RunFree(in journey);

        int generation;
        lock (_world.Gate)
        {
            _partings.RunLocked(in journey);
            _avatar.NetworkId = transfer.PlayerNetworkId;
            generation = _world.AdvanceGeneration();
        }

        _world.Post(WorldInboxEvent.ForZoneTransfer(
            transfer.PlayerNetworkId,
            transfer.WorldId,
            transfer.WorldKind,
            transfer.GeneratorKind,
            transfer.WorldSeed,
            transfer.Frequency,
            new Vector2(transfer.PositionX, transfer.PositionY),
            transfer.ServerTick,
            generation));
    }

    /// <summary>Builds the next zone's world; runs under the inbox drain.</summary>
    public void ApplyZoneTransfer(in WorldInboxEvent evt)
    {
        Departure arrival = new(Partings.Arrival, evt.WorldId, evt.ServerTick);
        _partings.RunFree(in arrival);
        lock (_world.Gate)
        {
            _avatar.NetworkId = evt.PlayerNetworkId;
            if (evt.WorldGeneration == 0)
            {
                _world.Entities.ForgetEverybody();
                _ = _world.AdvanceGeneration();
            }
            else
            {
                _world.Entities.ForgetAllButTheFigures(evt.PlayerNetworkId);
            }

            _partings.RunLocked(in arrival);
            if (evt.ServerTick > 0UL && _clock.TickRate > 0)
            {
                _clock.Time = evt.ServerTick / (double)_clock.TickRate;
            }

            _zone.InitializeZoneWorldLocked(
                ReplicatedWorld.Named(evt.WorldId),
                evt.WorldKind,
                ReplicatedWorld.Named(evt.GeneratorKind),
                evt.WorldSeed,
                evt.Frequency,
                evt.RejoinPosition);
        }

        _zone.Surroundings.AskMissingAround(evt.RejoinPosition);
    }
}
