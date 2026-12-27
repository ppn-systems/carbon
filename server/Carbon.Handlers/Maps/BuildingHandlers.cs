// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Contracts.Maps.Doors.C2S;
using Carbon.Handlers.Internal;
using Carbon.Maps.Building.Structures;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Carbon.Abstractions.Session;

namespace Carbon.Handlers.Maps;

/// <summary>Construction packets.</summary>
[PacketHandler("Carbon.Building")]
public sealed class BuildingHandlers
{
    private readonly IConnectionPort<IWorldBuildingService> _building;
    private readonly IWorldBuildRightsService _rights;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="BuildingHandlers"/> class.</summary>
    public BuildingHandlers(IConnectionPort<IWorldBuildingService> building, IWorldBuildRightsService rights, ISessionTransportRegistry transports)
    {
        _building = building ?? throw new ArgumentNullException(nameof(building));
        _rights = rights ?? throw new ArgumentNullException(nameof(rights));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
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
            !Enum.IsDefined((StructureKind)req.StructureType) ||
            req.Rotation > (byte)StructureRotation.West)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.StructurePlace, ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _building.Resolve(connectionId).SubmitPlaceStructureAsync(connectionId,
            req.TileX,
            req.TileY,
            (StructureKind)req.StructureType,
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
            !Enum.IsDefined((StructureKind)req.StructureType) ||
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
        WorldMutationOutcome outcome = await _building.Resolve(connectionId).SubmitPlaceStructureBatchAsync(connectionId,
            coords,
            (StructureKind)req.StructureType,
            (StructureRotation)req.Rotation).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.StructurePlaceBatch, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1105</c>. Demolishes an existing constructed structure within range.</summary>
    [PacketOpcode(MapOpCode.StructureDemolish)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleStructureDemolishAsync(IPacketContext<MapStructureDemolish> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.StructureDemolish, (connId, req) =>
            _building.Resolve(connId).SubmitDemolishStructureAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x1106</c>. Toggles a constructed door open or closed within range.</summary>
    [PacketOpcode(MapOpCode.DoorToggle)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleDoorToggleAsync(IPacketContext<MapDoorToggle> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.DoorToggle, (connId, req) =>
            _building.Resolve(connId).SubmitToggleDoorAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x1108</c>. Starts or continues repair work on a damaged constructed structure within range.</summary>
    [PacketOpcode(MapOpCode.StructureRepair)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleStructureRepairAsync(IPacketContext<MapStructureRepair> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.StructureRepair, (connId, req) =>
            _building.Resolve(connId).SubmitRepairStructureAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x1109</c>. Uninstalls a minifiable constructed structure within range and refunds its kit.</summary>
    [PacketOpcode(MapOpCode.StructureUninstall)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleStructureUninstallAsync(IPacketContext<MapStructureUninstall> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.StructureUninstall, (connId, req) =>
            _building.Resolve(connId).SubmitUninstallStructureAsync(connId, req.TileX, req.TileY));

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
        WorldMutationOutcome outcome = await _rights.SubmitBuildPermissionUpdateAsync(connectionId, targetName, req.Allow).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.BuildPermissionUpdate, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x110B</c>. Marks or clears an open-sky no-roof zone on a constructed tile within range.</summary>
    [PacketOpcode(MapOpCode.RoofToggle)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleRoofToggleAsync(IPacketContext<MapRoofToggle> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.RoofToggle, (connId, req) =>
            _building.Resolve(connId).SubmitToggleNoRoofAsync(connId, req.TileX, req.TileY, req.NoRoof));
}
