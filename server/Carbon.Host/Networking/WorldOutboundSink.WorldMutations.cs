// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking;

internal sealed partial class WorldOutboundSink
{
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
            using PacketScope<MapPropChanged> lease = PacketFactory<MapPropChanged>.Acquire();
            MapPropChanged pkt = lease.Value;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.Durability = durability;
            pkt.IsDestroyed = isDestroyed;
            pkt.GrowthStage = growthStage;
            await sender.BroadcastAsync(targets, pkt, nameof(MapPropChanged)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MapPropChanged), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    // The answer of a placement nobody waits for: the client says it as it says any refused placement.
    private static async Task DispatchBuildRefusalAsync(IConnection connection, OpStatus status, StreamSender sender)
    {
        try
        {
            using PacketScope<MutationResult> lease = PacketFactory<MutationResult>.Acquire();
            MutationResult pkt = lease.Value;
            pkt.Status = status;
            pkt.RequestOpCode = MapOpCode.StructurePlace;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MutationResult), ex);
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
            using PacketScope<MapStructureChanged> lease = PacketFactory<MapStructureChanged>.Acquire();
            MapStructureChanged pkt = lease.Value;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.StructureType = structureType;
            pkt.DoorState = doorState;
            pkt.IsDamaged = isDamaged;
            pkt.NoRoof = noRoof;
            await sender.BroadcastAsync(targets, pkt, nameof(MapStructureChanged)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MapStructureChanged), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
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
            using PacketScope<MapConstructionChanged> lease = PacketFactory<MapConstructionChanged>.Acquire();
            MapConstructionChanged pkt = lease.Value;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.StructureType = structureType;
            pkt.Rotation = rotation;
            pkt.Stage = stage;
            pkt.Size = size;
            pkt.Progress = progress;
            pkt.IsDeconstruction = isDeconstruction;
            await sender.BroadcastAsync(targets, pkt, nameof(MapConstructionChanged)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MapConstructionChanged), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }
}
