// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Building.S2C;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Contracts.Maps.Harvesting.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Changes of the map.</summary>
internal sealed class WorldMutationSink : IWorldMutationSink
{
    private readonly StreamSender _sender;

    public WorldMutationSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchPropChangedAsync(targets!, tileX, tileY, durability, isDestroyed, growthStage, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchStructureChangedAsync(targets!, tileX, tileY, structureType, doorState, isDamaged, noRoof, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendBuildRefusal(ulong connectionId, OpStatus status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? connection) && connection is not null)
        {
            _ = DispatchBuildRefusalAsync(connection, status, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendConstructionChanged(
        ReadOnlySpan<ulong> recipientConnectionIds,
        int tileX,
        int tileY,
        byte structureType,
        byte rotation,
        byte stage,
        byte size,
        float progress,
        bool isDeconstruction)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchConstructionChangedAsync(targets!, tileX, tileY, structureType, rotation, stage, size, progress, isDeconstruction, _sender);
        }
    }

    private static async Task DispatchPropChangedAsync(
        List<IConnection> targets,
        int tileX,
        int tileY,
        float durability,
        bool isDestroyed,
        byte growthStage,
        StreamSender sender)
    {
        try
        {
            using PacketScope<MapPropChangedEvent> lease = PacketFactory<MapPropChangedEvent>.Acquire();
            MapPropChangedEvent pkt = lease.Value;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.Durability = durability;
            pkt.IsDestroyed = isDestroyed;
            pkt.GrowthStage = growthStage;
            await sender.BroadcastAsync(targets, pkt, nameof(MapPropChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MapPropChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    // The answer of a placement nobody waits for: the client says it as it says any refused placement.
    private static async Task DispatchBuildRefusalAsync(IConnection connection, OpStatus status, StreamSender sender)
    {
        try
        {
            using PacketScope<MutationResultEvent> lease = PacketFactory<MutationResultEvent>.Acquire();
            MutationResultEvent pkt = lease.Value;
            pkt.Status = status;
            pkt.RequestOpCode = MapOpCode.PlaceStructure;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MutationResultEvent), ex);
        }
    }

    private static async Task DispatchStructureChangedAsync(
        List<IConnection> targets,
        int tileX,
        int tileY,
        byte structureType,
        byte doorState,
        bool isDamaged,
        bool noRoof,
        StreamSender sender)
    {
        try
        {
            using PacketScope<MapStructureChangedEvent> lease = PacketFactory<MapStructureChangedEvent>.Acquire();
            MapStructureChangedEvent pkt = lease.Value;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.StructureType = structureType;
            pkt.DoorState = doorState;
            pkt.IsDamaged = isDamaged;
            pkt.NoRoof = noRoof;
            await sender.BroadcastAsync(targets, pkt, nameof(MapStructureChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MapStructureChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchConstructionChangedAsync(
        List<IConnection> targets,
        int tileX,
        int tileY,
        byte structureType,
        byte rotation,
        byte stage,
        byte size,
        float progress,
        bool isDeconstruction,
        StreamSender sender)
    {
        try
        {
            using PacketScope<MapConstructionChangedEvent> lease = PacketFactory<MapConstructionChangedEvent>.Acquire();
            MapConstructionChangedEvent pkt = lease.Value;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.StructureType = structureType;
            pkt.Rotation = rotation;
            pkt.Stage = stage;
            pkt.Size = size;
            pkt.Progress = progress;
            pkt.IsDeconstruction = isDeconstruction;
            await sender.BroadcastAsync(targets, pkt, nameof(MapConstructionChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MapConstructionChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    /// <inheritdoc/>
    public void SendFarmPlot(ReadOnlySpan<ulong> recipientConnectionIds, FarmPlotSnapshot plot)
    {
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            if (_sender.TryResolveConnection(recipientConnectionIds[i], out IConnection? conn) && conn is not null)
            {
                _ = DispatchFarmPlotAsync(conn, plot, _sender);
            }
        }
    }

    private static async Task DispatchFarmPlotAsync(IConnection connection, FarmPlotSnapshot plot, StreamSender sender)
    {
        try
        {
            using PacketScope<FarmPlotsChangedEvent> lease = PacketFactory<FarmPlotsChangedEvent>.Acquire();
            FarmPlotsChangedEvent pkt = lease.Value;
            pkt.TileXs = [plot.TileX];
            pkt.TileYs = [plot.TileY];
            pkt.Crops = [plot.Crop];
            pkt.PlotFlags = [plot.Flags];
            pkt.GrownSeconds = [plot.GrownSeconds];
            pkt.WateredSeconds = [plot.WateredSeconds];
            await sender.SendAsync(connection, pkt, nameof(FarmPlotsChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FarmPlotsChangedEvent), ex);
        }
    }
}
