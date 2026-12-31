// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Farming.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.World.Environment;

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
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.PlantCrop, _farming, static (farming, connId, req) =>
            farming.Resolve(connId).SubmitPlantAsync(connId, req.TileX, req.TileY));

    /// <summary>Waters a plot or fills the can.</summary>
    [PacketOpcode(MapOpCode.WaterPlot)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleWaterPlotAsync(IPacketContext<WaterPlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.WaterPlot, _farming, static (farming, connId, req) =>
            farming.Resolve(connId).SubmitWaterAsync(connId, req.TileX, req.TileY));

    /// <summary>Harvests a ripe crop.</summary>
    [PacketOpcode(MapOpCode.HarvestPlot)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleHarvestPlotAsync(IPacketContext<HarvestPlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.HarvestPlot, _farming, static (farming, connId, req) =>
            farming.Resolve(connId).SubmitHarvestAsync(connId, req.TileX, req.TileY));

    /// <summary>Pulls up what stands on a plot.</summary>
    [PacketOpcode(MapOpCode.ClearPlot)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleClearPlotAsync(IPacketContext<ClearPlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.ClearPlot, _farming, static (farming, connId, req) =>
            farming.Resolve(connId).SubmitClearPlotAsync(connId, req.TileX, req.TileY));
}
