// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Farming.C2S;
using Carbon.Maps.Farming;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Farming;

/// <summary>Farming packets (ADR-103).</summary>
[PacketHandler("Carbon.Farming")]
public sealed class FarmHandlers
{
    private const string Budget = "maps:farming";

    private readonly IConnectionPort<IWorldFarmingService> _farming;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="FarmHandlers"/> class.</summary>
    public FarmHandlers(IConnectionPort<IWorldFarmingService> farming, ISessionTransportRegistry transports)
    {
        _farming = farming ?? throw new ArgumentNullException(nameof(farming));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Sows the held seed (ADR-103).</summary>
    [PacketOpcode(MapOpCode.PlantCrop)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandlePlantCropAsync(IPacketContext<PlantCrop> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.PlantCrop, (connId, req) =>
            _farming.Resolve(connId).SubmitFarmActionAsync(connId, FarmActionKind.Plant, req.TileX, req.TileY));

    /// <summary>Waters a plot or fills the can.</summary>
    [PacketOpcode(MapOpCode.WaterPlot)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleWaterPlotAsync(IPacketContext<WaterPlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.WaterPlot, (connId, req) =>
            _farming.Resolve(connId).SubmitFarmActionAsync(connId, FarmActionKind.Water, req.TileX, req.TileY));

    /// <summary>Harvests a ripe crop.</summary>
    [PacketOpcode(MapOpCode.HarvestPlot)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleHarvestPlotAsync(IPacketContext<HarvestPlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.HarvestPlot, (connId, req) =>
            _farming.Resolve(connId).SubmitFarmActionAsync(connId, FarmActionKind.Harvest, req.TileX, req.TileY));

    /// <summary>Pulls up what stands on a plot.</summary>
    [PacketOpcode(MapOpCode.ClearPlot)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleClearPlotAsync(IPacketContext<ClearPlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.ClearPlot, (connId, req) =>
            _farming.Resolve(connId).SubmitFarmActionAsync(connId, FarmActionKind.Clear, req.TileX, req.TileY));
}
