// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Items.Smelting.S2C;
using Carbon.Maps.Building.Furnaces;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Furnace windows (ADR-053): one pooled status per watching player.</summary>
internal sealed class FurnaceOutboundSink : IFurnaceOutboundSink
{
    private readonly StreamSender _sender;

    public FurnaceOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendFurnaceStatus(ulong connectionId, in FurnaceStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFurnaceStatusAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchFurnaceStatusAsync(IConnection connection, FurnaceStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<FurnaceStatus> lease = PacketFactory<FurnaceStatus>.Acquire();
            FurnaceStatus pkt = lease.Value;
            FurnaceState f = status.Furnace;
            pkt.Status = status.Status;
            pkt.TileX = status.TileX;
            pkt.TileY = status.TileY;
            pkt.InputItemId = f.InputItemId;
            pkt.InputCount = f.InputCount;
            pkt.FuelItemId = f.FuelItemId;
            pkt.FuelCount = f.FuelCount;
            pkt.OutputItemId = f.OutputItemId;
            pkt.OutputCount = f.OutputCount;
            pkt.FuelCharge = f.FuelCharge;
            pkt.FuelChargeMax = f.FuelChargeMax;
            pkt.ProgressSeconds = status.ProgressSeconds;
            pkt.SmeltSeconds = status.SmeltSeconds;
            pkt.IsLit = status.IsLit;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FurnaceStatus), ex);
        }
    }
}
