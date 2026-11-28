// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Handlers.Internal;
using Carbon.Maps.Building.Structures;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Maps;

/// <summary>
/// Packet handlers for chunk delta streaming, harvesting, and construction.
/// </summary>
[PacketHandler("Carbon.Maps")]
public sealed partial class MapHandlers
{
    private readonly IWorldMapService _world;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="MapHandlers"/> class.</summary>
    /// <param name="world">World map service.</param>
    /// <param name="transports">Session transport registry.</param>
    public MapHandlers(IWorldMapService world, ISessionTransportRegistry transports)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x1102</c>. Streams chunk delta state when newer than the client's cached revision.</summary>
    [PacketOpcode(MapOpCode.ChunkRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(30, 20)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleChunkRequestAsync(IPacketContext<MapChunkRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while it is suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        MapChunkRequest req = context.Packet;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        int chunkX = req.ChunkX;
        int chunkY = req.ChunkY;

        MapChunkDelta? snapshot = null;
        try
        {
            if (_world.TryCreateChunkDeltaPacket(connectionId, chunkX, chunkY, req.KnownRevision, out snapshot) && snapshot is not null)
            {
                using PacketScope<MapChunkDelta> lease = PacketFactory<MapChunkDelta>.Acquire();
                MapChunkDelta row = lease.Value;
                row.IsEndOfStream = false;
                row.IsTerminator = false;
                row.ChunkX = snapshot.ChunkX;
                row.ChunkY = snapshot.ChunkY;
                row.Revision = snapshot.Revision;
                row.TileIndices = snapshot.TileIndices;
                row.TileBiomes = snapshot.TileBiomes;
                row.TileHeightLevels = snapshot.TileHeightLevels;
                row.TileVariants = snapshot.TileVariants;
                row.TileTraits = snapshot.TileTraits;
                row.PropIndices = snapshot.PropIndices;
                row.PropDurabilities = snapshot.PropDurabilities;
                row.PropDestroyed = snapshot.PropDestroyed;
                row.PropGrowthStages = snapshot.PropGrowthStages;
                row.PlantedIndices = snapshot.PlantedIndices;
                row.PlantedTypes = snapshot.PlantedTypes;
                row.StructureIndices = snapshot.StructureIndices;
                row.StructureTypes = snapshot.StructureTypes;
                row.StructureDurabilities = snapshot.StructureDurabilities;
                row.StructureDoorStates = snapshot.StructureDoorStates;
                row.StructureConnectivities = snapshot.StructureConnectivities;
                row.SiteIndices = snapshot.SiteIndices;
                row.SiteTypes = snapshot.SiteTypes;
                row.SiteRotations = snapshot.SiteRotations;
                row.SiteStages = snapshot.SiteStages;
                row.SiteSizes = snapshot.SiteSizes;
                row.SiteWorkDone = snapshot.SiteWorkDone;
                row.SiteOwnerIds = snapshot.SiteOwnerIds;
                row.RecordIndices = snapshot.RecordIndices;
                row.RecordOwnerIds = snapshot.RecordOwnerIds;
                row.RecordAnchorOffsets = snapshot.RecordAnchorOffsets;
                row.RecordRotations = snapshot.RecordRotations;
                row.RecordFloorsBeneath = snapshot.RecordFloorsBeneath;
                await sender.ReplyAsync(row).ConfigureAwait(false);
            }
        }
        finally
        {
            snapshot?.Dispose();
        }

        using PacketScope<MapChunkDelta> termLease = PacketFactory<MapChunkDelta>.Acquire();
        MapChunkDelta terminator = termLease.Value;
        terminator.IsEndOfStream = true;
        terminator.IsTerminator = true;
        terminator.ChunkX = chunkX;
        terminator.ChunkY = chunkY;
        await sender.ReplyAsync(terminator).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1103</c>. Applies tool-tiered harvesting damage to a natural prop within range.</summary>
    [PacketOpcode(MapOpCode.PropHarvest)]
    [PacketPermission(PermissionLevel.USER)]
    public async ValueTask HandlePropHarvestAsync(IPacketContext<MapPropHarvest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapPropHarvest req = context.Packet;
        IPacketSender sender = context.Sender;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitHarvestPropAsync(connectionId, req.TileX, req.TileY).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.PropHarvest).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1104</c>. Places a player structure on a valid walkable tile within range.</summary>
    [PacketOpcode(MapOpCode.StructurePlace)]
    [PacketPermission(PermissionLevel.USER)]
    public async ValueTask HandleStructurePlaceAsync(IPacketContext<MapStructurePlace> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapStructurePlace req = context.Packet;
        IPacketSender sender = context.Sender;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitPlaceStructureAsync(
            connectionId,
            req.TileX,
            req.TileY,
            (StructureType)req.StructureType).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.StructurePlace).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1105</c>. Demolishes an existing constructed structure within range.</summary>
    [PacketOpcode(MapOpCode.StructureDemolish)]
    [PacketPermission(PermissionLevel.USER)]
    public async ValueTask HandleStructureDemolishAsync(IPacketContext<MapStructureDemolish> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapStructureDemolish req = context.Packet;
        IPacketSender sender = context.Sender;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitDemolishStructureAsync(connectionId, req.TileX, req.TileY).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.StructureDemolish).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1106</c>. Toggles a constructed door open or closed within range.</summary>
    [PacketOpcode(MapOpCode.DoorToggle)]
    [PacketPermission(PermissionLevel.USER)]
    public async ValueTask HandleDoorToggleAsync(IPacketContext<MapDoorToggle> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapDoorToggle req = context.Packet;
        IPacketSender sender = context.Sender;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitToggleDoorAsync(connectionId, req.TileX, req.TileY).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.DoorToggle).ConfigureAwait(false);
    }
}
