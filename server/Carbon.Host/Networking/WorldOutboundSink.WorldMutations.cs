// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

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
    public void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchStructureChangedAsync(targets!, tileX, tileY, structureType, doorState, _logger);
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
        using PacketScope<MapPropChanged> lease = PacketFactory<MapPropChanged>.Acquire();
        MapPropChanged pkt = lease.Value;
        pkt.TileX = tileX;
        pkt.TileY = tileY;
        pkt.Durability = durability;
        pkt.IsDestroyed = isDestroyed;
        pkt.GrowthStage = growthStage;
        await BroadcastToTargetsAsync(targets, pkt, nameof(MapPropChanged), logger).ConfigureAwait(false);
    }

    private static async Task DispatchStructureChangedAsync(
        List<IConnection> targets,
        int tileX,
        int tileY,
        byte structureType,
        byte doorState,
        ILogger logger)
    {
        using PacketScope<MapStructureChanged> lease = PacketFactory<MapStructureChanged>.Acquire();
        MapStructureChanged pkt = lease.Value;
        pkt.TileX = tileX;
        pkt.TileY = tileY;
        pkt.StructureType = structureType;
        pkt.DoorState = doorState;
        await BroadcastToTargetsAsync(targets, pkt, nameof(MapStructureChanged), logger).ConfigureAwait(false);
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
}
