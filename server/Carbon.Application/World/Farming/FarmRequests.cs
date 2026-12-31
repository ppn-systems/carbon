// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Maps.Farming;

namespace Carbon.Application.World.Farming;

/// <summary>What a player asks of the fields. A world without fields forbids every action and has no plots.</summary>
internal sealed class FarmRequests(FarmFields? fields, WorldCommandQueue commands) : IWorldFarmingService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds =>
        [WorldCommandKind.FarmPlant, WorldCommandKind.FarmWater, WorldCommandKind.FarmHarvest, WorldCommandKind.FarmClear];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlantAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.FarmPlant, connectionId, tileX: tileX, tileY: tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitWaterAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.FarmWater, connectionId, tileX: tileX, tileY: tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitHarvestAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.FarmHarvest, connectionId, tileX: tileX, tileY: tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitClearPlotAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.FarmClear, connectionId, tileX: tileX, tileY: tileY);

    /// <summary>Does the action with the held item on the spot; a refused request changes nothing.</summary>
    public OpStatus TryFarmAction(ulong connectionId, FarmActionKind action, int tileX, int tileY) =>
        fields?.Hand.Act(connectionId, action, tileX, tileY) ?? OpStatus.Forbidden;

    /// <inheritdoc/>
    public bool TryPopulateFarmPlotSync(ulong connectionId, int chunkX, int chunkY, int start, FarmPlotsChangedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        return fields?.Chunks.TryPopulate(connectionId, chunkX, chunkY, start, packet) ?? false;
    }

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) =>
        new(this.TryFarmAction(command.ConnectionId, ActionOf(command.Kind), command.TileX, command.TileY), 0);

    private static FarmActionKind ActionOf(WorldCommandKind kind) =>
        kind == WorldCommandKind.FarmPlant ? FarmActionKind.Plant
        : kind == WorldCommandKind.FarmWater ? FarmActionKind.Water
        : kind == WorldCommandKind.FarmHarvest ? FarmActionKind.Harvest
        : FarmActionKind.Clear;
}
