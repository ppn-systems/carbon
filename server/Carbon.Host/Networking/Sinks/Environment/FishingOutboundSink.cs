// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Environment;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Simulation.Fishing;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks.Environment;

/// <summary>Casts, to their angler (ADR-083) and to those who see them (ADR-153).</summary>
internal sealed class FishingOutboundSink : IFishingOutboundSink
{
    private readonly StreamSender _sender;

    public FishingOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendFishingChangedEvent(
        ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId, bool isPerfect,
        uint grams, FishSize size, bool isRecord, uint baitId)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFishingChangedEventAsync(conn, phase, tileX, tileY, itemId, isPerfect, grams, size, isRecord, baitId, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendFishFightStartedEvent(ulong connectionId, FishFightSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFishFightStartedEventAsync(conn, setup, _sender);
        }
    }

    private static async Task DispatchFishFightStartedEventAsync(IConnection connection, FishFightSetup setup, StreamSender sender)
    {
        try
        {
            ReadOnlySpan<FishMove> moves = setup.Moves.Span;
            FishMoveWire[] rows = new FishMoveWire[moves.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = new FishMoveWire { Target = moves[i].Target, Steps = moves[i].Steps };
            }

            using PacketScope<FishFightStartedEvent> lease = PacketFactory<FishFightStartedEvent>.Acquire();
            FishFightStartedEvent pkt = lease.Value;
            pkt.ZoneSize = (ushort)setup.ZoneSize;
            pkt.MarkStart = (ushort)setup.MarkStart;
            pkt.GaugeStart = (ushort)setup.GaugeStart;
            pkt.Fill = (ushort)setup.Fill;
            pkt.Drain = (ushort)setup.Drain;
            pkt.GraceSteps = (ushort)setup.GraceSteps;
            pkt.MaxSteps = (ushort)setup.MaxSteps;
            pkt.Rise = (ushort)setup.Rise;
            pkt.Fall = (ushort)setup.Fall;
            pkt.TopSpeed = (ushort)setup.TopSpeed;
            pkt.Bounce = (ushort)setup.Bounce;
            pkt.Moves = rows;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FishFightStartedEvent), ex);
        }
    }

    /// <inheritdoc/>
    public void SendAnglerSeenEvent(
        ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, SeenCast cast, int tileX, int tileY, ushort itemId, FishSize size)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchAnglerSeenEventAsync(targets!, networkId, cast, tileX, tileY, itemId, size, _sender);
        }
    }

    private static async Task DispatchAnglerSeenEventAsync(
        List<IConnection> targets, ulong networkId, SeenCast cast, int tileX, int tileY, ushort itemId, FishSize size, StreamSender sender)
    {
        try
        {
            using PacketScope<AnglerSeenEvent> lease = PacketFactory<AnglerSeenEvent>.Acquire();
            AnglerSeenEvent pkt = lease.Value;
            pkt.NetworkId = networkId;
            pkt.Cast = cast;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.ItemId = itemId;
            pkt.Size = size;
            await sender.BroadcastAsync(targets, pkt, nameof(AnglerSeenEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(AnglerSeenEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchFishingChangedEventAsync(
        IConnection connection, FishingPhase phase, int tileX, int tileY, uint itemId, bool isPerfect,
        uint grams, FishSize size, bool isRecord, uint baitId, StreamSender sender)
    {
        try
        {
            using PacketScope<FishingChangedEvent> lease = PacketFactory<FishingChangedEvent>.Acquire();
            FishingChangedEvent pkt = lease.Value;
            pkt.Phase = phase;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.ItemId = (ushort)itemId;
            pkt.IsPerfect = isPerfect;
            pkt.WeightGrams = grams;
            pkt.Size = size;
            pkt.IsRecord = isRecord;
            pkt.BaitId = (ushort)baitId;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FishingChangedEvent), ex);
        }
    }
}
