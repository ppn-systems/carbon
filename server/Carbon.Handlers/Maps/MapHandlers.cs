// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Handlers.Internal;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Networking;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Handlers.Maps;

/// <summary>
/// Packet handlers for chunk delta streaming, harvesting, and construction.
/// </summary>
[PacketHandler("Carbon.Maps")]
public sealed partial class MapHandlers
{
    private readonly IWorldMapService _world;
    private readonly ISessionTransportRegistry _transports;
    private readonly TypedObjectPool<ChunkDeltaColumns> _chunkColumns;

    /// <summary>Initializes a new instance of the <see cref="MapHandlers"/> class.</summary>
    /// <param name="world">World map service.</param>
    /// <param name="transports">Session transport registry.</param>
    public MapHandlers(IWorldMapService world, ISessionTransportRegistry transports)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
        _chunkColumns = ObjectPool.Default.CreateTypedPool<ChunkDeltaColumns>();
    }

    /// <summary>Opcode <c>0x1102</c>. Streams chunk delta state when newer than the client's cached revision.</summary>
    [PacketOpcode(MapOpCode.ChunkRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(60, 40)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleChunkRequestAsync(IPacketContext<MapChunkRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while it is suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        MapChunkRequest req = context.Packet;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        int chunkX = req.ChunkX;
        int chunkY = req.ChunkY;
        uint knownRevision = req.KnownRevision;

        ChunkDeltaColumns columns = _chunkColumns.Get();
        try
        {
            using PacketScope<MapChunkDelta> lease = PacketFactory<MapChunkDelta>.Acquire();
            if (_world.TryPopulateChunkDeltaPacket(connectionId, chunkX, chunkY, knownRevision, lease.Value, isEndOfStream: false, columns))
            {
                try
                {
                    await sender.ReplyAsync(lease.Value, ct).ConfigureAwait(false);
                }
                finally
                {
                    ChunkDeltaColumns.ClearPacket(lease.Value);
                }
            }
        }
        finally
        {
            _chunkColumns.Return(columns);
        }

        using PacketScope<MapChunkDelta> termLease = PacketFactory<MapChunkDelta>.Acquire();
        MapChunkDelta terminator = termLease.Value;
        terminator.IsEndOfStream = true;
        terminator.IsTerminator = true;
        terminator.ChunkX = chunkX;
        terminator.ChunkY = chunkY;
        await sender.ReplyAsync(terminator, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1103</c>. Applies tool-tiered harvesting damage to a natural prop within range.</summary>
    [PacketOpcode(MapOpCode.PropHarvest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandlePropHarvestAsync(IPacketContext<MapPropHarvest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapPropHarvest req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitHarvestPropAsync(connectionId, req.TileX, req.TileY).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.PropHarvest, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1104</c>. Places a player structure blueprint on a valid tile within range (requires owning a matching kit).</summary>
    [PacketOpcode(MapOpCode.StructurePlace)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleStructurePlaceAsync(IPacketContext<MapStructurePlace> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapStructurePlace req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        if (req.StructureType == 0 ||
            !Enum.IsDefined((StructureType)req.StructureType) ||
            req.Rotation > (byte)StructureRotation.West)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.StructurePlace, ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _world.SubmitPlaceStructureAsync(
            connectionId,
            req.TileX,
            req.TileY,
            (StructureType)req.StructureType,
            (StructureRotation)req.Rotation).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.StructurePlace, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1107</c>. Places a batch of blueprints along a dragged line or rectangle (ADR-046).</summary>
    [PacketOpcode(MapOpCode.StructurePlaceBatch)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleStructurePlaceBatchAsync(IPacketContext<MapStructurePlaceBatch> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapStructurePlaceBatch req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        if (req.StructureType == 0 ||
            !Enum.IsDefined((StructureType)req.StructureType) ||
            req.Rotation > (byte)StructureRotation.West ||
            req.TileXs is not { Length: > 0 and <= MapStructurePlaceBatch.MaxTiles } xs ||
            req.TileYs is not { Length: int yLen } ys ||
            yLen != xs.Length)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.StructurePlaceBatch, ct).ConfigureAwait(false);
            return;
        }

        (int X, int Y)[] coords = new (int X, int Y)[xs.Length];
        for (int i = 0; i < xs.Length; i++)
        {
            coords[i] = (xs[i], ys[i]);
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _world.SubmitPlaceStructureBatchAsync(
            connectionId,
            coords,
            (StructureType)req.StructureType,
            (StructureRotation)req.Rotation).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.StructurePlaceBatch, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1105</c>. Demolishes an existing constructed structure within range.</summary>
    [PacketOpcode(MapOpCode.StructureDemolish)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleStructureDemolishAsync(IPacketContext<MapStructureDemolish> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapStructureDemolish req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitDemolishStructureAsync(connectionId, req.TileX, req.TileY).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.StructureDemolish, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1106</c>. Toggles a constructed door open or closed within range.</summary>
    [PacketOpcode(MapOpCode.DoorToggle)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleDoorToggleAsync(IPacketContext<MapDoorToggle> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapDoorToggle req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitToggleDoorAsync(connectionId, req.TileX, req.TileY).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.DoorToggle, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1108</c>. Starts or continues repair work on a damaged constructed structure within range.</summary>
    [PacketOpcode(MapOpCode.StructureRepair)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleStructureRepairAsync(IPacketContext<MapStructureRepair> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapStructureRepair req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitRepairStructureAsync(connectionId, req.TileX, req.TileY).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.StructureRepair, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1109</c>. Uninstalls a minifiable constructed structure within range and refunds its kit.</summary>
    [PacketOpcode(MapOpCode.StructureUninstall)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleStructureUninstallAsync(IPacketContext<MapStructureUninstall> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapStructureUninstall req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitUninstallStructureAsync(connectionId, req.TileX, req.TileY).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.StructureUninstall, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x110A</c>. Grants or revokes shared building and door access for a named character.</summary>
    [PacketOpcode(MapOpCode.BuildPermissionUpdate)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleBuildPermissionUpdateAsync(IPacketContext<MapBuildPermissionUpdate> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapBuildPermissionUpdate req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        string targetName = req.TargetCharacterName ?? string.Empty;
        if (string.IsNullOrWhiteSpace(targetName) || targetName.Length > 32)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.BuildPermissionUpdate, ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _world.SubmitBuildPermissionUpdateAsync(connectionId, targetName, req.Allow).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.BuildPermissionUpdate, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x110B</c>. Marks or clears an open-sky no-roof zone on a constructed tile within range.</summary>
    [PacketOpcode(MapOpCode.RoofToggle)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleRoofToggleAsync(IPacketContext<MapRoofToggle> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MapRoofToggle req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitToggleNoRoofAsync(connectionId, req.TileX, req.TileY, req.NoRoof).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.RoofToggle, ct).ConfigureAwait(false);
    }
}
