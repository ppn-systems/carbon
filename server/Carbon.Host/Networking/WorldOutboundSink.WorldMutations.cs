// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking;

internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchPropChangedAsync(targets!, tileX, tileY, durability, isDestroyed, growthStage, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchStructureChangedAsync(targets!, tileX, tileY, structureType, doorState, isDamaged, noRoof, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendBuildRefusal(ulong connectionId, OpStatus status)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? connection) && connection is not null)
        {
            _ = DispatchBuildRefusalAsync(connection, status, _logger);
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
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchConstructionChangedAsync(targets!, tileX, tileY, structureType, rotation, stage, size, progress, isDeconstruction, _logger);
        }
    }

    private static async Task DispatchPropChangedAsync(
        List<IConnection> targets,
        int tileX,
        int tileY,
        float durability,
        bool isDestroyed,
        byte growthStage,
        ILogger logger)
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
            await BroadcastToTargetsAsync(targets, pkt, nameof(MapPropChanged), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(MapPropChanged), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    // The answer of a placement nobody waits for: the client says it as it says any refused placement.
    private static async Task DispatchBuildRefusalAsync(IConnection connection, OpStatus status, ILogger logger)
    {
        try
        {
            using PacketScope<MutationResult> lease = PacketFactory<MutationResult>.Acquire();
            MutationResult pkt = lease.Value;
            pkt.Status = status;
            pkt.RequestOpCode = MapOpCode.StructurePlace;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(MutationResult), ex);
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
        ILogger logger)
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
            await BroadcastToTargetsAsync(targets, pkt, nameof(MapStructureChanged), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(MapStructureChanged), ex);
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
        ILogger logger)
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
            await BroadcastToTargetsAsync(targets, pkt, nameof(MapConstructionChanged), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(MapConstructionChanged), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }
}
