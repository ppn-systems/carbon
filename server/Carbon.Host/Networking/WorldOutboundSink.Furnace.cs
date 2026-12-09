// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Items.S2C;
using Carbon.Maps.Building.Furnaces;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Host.Networking;

// Furnace windows (ADR-053): one pooled FurnaceStatus per watching player.
internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendFurnaceStatus(ulong connectionId, in FurnaceStatusSnapshot status)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFurnaceStatusAsync(conn, status, _logger);
        }
    }

    private static async Task DispatchFurnaceStatusAsync(IConnection connection, FurnaceStatusSnapshot status, ILogger logger)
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

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(FurnaceStatus), ex);
        }
    }
}
