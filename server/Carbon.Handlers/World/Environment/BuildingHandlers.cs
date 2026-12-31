// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Contracts.Maps.Doors.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.World.Environment;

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

    /// <summary>Opcode <c>0x3020</c>. Places a player structure blueprint on a valid tile within range (requires owning a matching kit).</summary>
    [PacketOpcode(MapOpCode.PlaceStructure)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandlePlaceStructureAsync(IPacketContext<PlaceStructure> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        PlaceStructure req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        if (req.StructureType == StructureKind.None ||
            !Enum.IsDefined(req.StructureType) ||
            req.Rotation > StructureRotation.West)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.PlaceStructure, ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _building.Resolve(connectionId).SubmitPlaceStructureAsync(connectionId,
            req.TileX,
            req.TileY,
            req.StructureType,
            req.Rotation).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.PlaceStructure, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x3024</c>. Places a batch of blueprints along a dragged line or rectangle (ADR-046).</summary>
    [PacketOpcode(MapOpCode.PlaceStructureBatch)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandlePlaceStructureBatchAsync(IPacketContext<PlaceStructureBatch> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        PlaceStructureBatch req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        if (req.StructureType == StructureKind.None ||
            !Enum.IsDefined(req.StructureType) ||
            req.Rotation > StructureRotation.West ||
            req.Tiles.Length == 0)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.PlaceStructureBatch, ct).ConfigureAwait(false);
            return;
        }

        (int X, int Y)[] coords = Array.ConvertAll(req.Tiles, static t => (t.TileX, t.TileY));

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _building.Resolve(connectionId).SubmitPlaceStructureBatchAsync(connectionId,
            coords,
            req.StructureType,
            req.Rotation).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.PlaceStructureBatch, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x3022</c>. Demolishes an existing constructed structure within range.</summary>
    [PacketOpcode(MapOpCode.DemolishStructure)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleDemolishStructureAsync(IPacketContext<DemolishStructure> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.DemolishStructure, _building, static (building, connId, req) =>
            building.Resolve(connId).SubmitDemolishStructureAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x3040</c>. Toggles a constructed door open or closed within range.</summary>
    [PacketOpcode(MapOpCode.ToggleDoor)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleToggleDoorAsync(IPacketContext<ToggleDoor> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.ToggleDoor, _building, static (building, connId, req) =>
            building.Resolve(connId).SubmitToggleDoorAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x3026</c>. Starts or continues repair work on a damaged constructed structure within range.</summary>
    [PacketOpcode(MapOpCode.RepairStructure)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleRepairStructureAsync(IPacketContext<RepairStructure> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.RepairStructure, _building, static (building, connId, req) =>
            building.Resolve(connId).SubmitRepairStructureAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x3028</c>. Uninstalls a minifiable constructed structure within range and refunds its kit.</summary>
    [PacketOpcode(MapOpCode.UninstallStructure)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleUninstallStructureAsync(IPacketContext<UninstallStructure> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.UninstallStructure, _building, static (building, connId, req) =>
            building.Resolve(connId).SubmitUninstallStructureAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x302A</c>. Grants or revokes shared building and door access for a named character.</summary>
    [PacketOpcode(MapOpCode.SetBuildAccess)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleSetBuildAccessAsync(IPacketContext<SetBuildAccess> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        SetBuildAccess req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        string targetName = req.TargetCharacterName;
        if (string.IsNullOrWhiteSpace(targetName))
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, MapOpCode.SetBuildAccess, ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _rights.SubmitBuildPermissionUpdateAsync(connectionId, targetName, req.Allow).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, MapOpCode.SetBuildAccess, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x302C</c>. Marks or clears an open-sky no-roof zone on a constructed tile within range.</summary>
    [PacketOpcode(MapOpCode.SetNoRoofZone)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleSetNoRoofZoneAsync(IPacketContext<SetNoRoofZone> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.SetNoRoofZone, _building, static (building, connId, req) =>
            building.Resolve(connId).SubmitToggleNoRoofAsync(connId, req.TileX, req.TileY, req.NoRoof));
}
