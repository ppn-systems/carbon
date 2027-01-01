// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Environment;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Abstractions.World.Travel;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Contracts.Maps.Travel.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Hosting.Networking.Sinks.Environment;

/// <summary>The sky and zone transfers.</summary>
internal sealed class WorldEnvironmentSink : IWorldEnvironmentSink
{
    private readonly StreamSender _sender;

    public WorldEnvironmentSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            StreamSender.Forget(DispatchWorldEnvironmentAsync(conn, environment, _sender));
        }
    }

    /// <inheritdoc/>
    public void SendWorldZoneTransferredEvent(ulong connectionId, in WorldTransferOutcome transfer)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            StreamSender.Forget(DispatchWorldZoneTransferredEventAsync(conn, transfer, _sender));
        }
    }

    private static async ValueTask DispatchWorldEnvironmentAsync(
        IConnection connection,
        WorldEnvironmentSnapshot environment,
        StreamSender sender)
    {
        using PacketScope<WorldEnvironmentChangedEvent> lease = PacketFactory<WorldEnvironmentChangedEvent>.Acquire();
        WorldEnvironmentChangedEvent pkt = lease.Value;
        pkt.TimeOffsetTicks = environment.TimeOffsetTicks;
        pkt.IsTimeFrozen = environment.IsTimeFrozen;
        pkt.FrozenHour = environment.FrozenHour;
        pkt.Weather = environment.Weather;
        pkt.RainIntensity = environment.RainIntensity;
        pkt.ServerTick = environment.ServerTick;
        pkt.ActiveNightEvent = environment.ActiveNightEvent;
        pkt.NightEventPhase = environment.NightEventPhase;
        pkt.HasMoonPhaseOverride = WorldEnvironmentChangedEvent.TryDecodeMoonPhaseOverride(environment.MoonPhaseOverride, out MoonPhase heldPhase);
        pkt.MoonPhaseOverride = heldPhase;
        pkt.ScheduleRains = environment.ScheduleRains;
        await sender.SendAsync(connection, pkt, nameof(WorldEnvironmentChangedEvent)).ConfigureAwait(false);
    }

    private static async ValueTask DispatchWorldZoneTransferredEventAsync(
        IConnection connection,
        WorldTransferOutcome transfer,
        StreamSender sender)
    {
        using PacketScope<WorldZoneTransferredEvent> lease = PacketFactory<WorldZoneTransferredEvent>.Acquire();
        WorldZoneTransferredEvent pkt = lease.Value;
        pkt.PlayerNetworkId = transfer.PlayerNetworkId;
        pkt.WorldId = transfer.WorldId;
        pkt.WorldKind = transfer.WorldKind;
        pkt.GeneratorKind = transfer.GeneratorKind;
        pkt.WorldSeed = transfer.WorldSeed;
        pkt.Frequency = transfer.Frequency;
        pkt.PositionX = transfer.PositionX;
        pkt.PositionY = transfer.PositionY;
        pkt.ServerTick = transfer.ServerTick;
        try
        {
            await sender.SendAsync(connection, pkt, nameof(WorldZoneTransferredEvent)).ConfigureAwait(false);
        }
        finally
        {
            pkt.WorldId = string.Empty;
            pkt.GeneratorKind = string.Empty;
        }
    }
}
