// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Construction.Doors;
using Carbon.Application.World.Construction.Placement;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Application.World.Construction;

/// <summary>What a player asks of the structures of one world. Placing by packet needs the build tool in hand.</summary>
internal sealed class BuildingRequests(
    PlacementRequests placements,
    StructureRequests structures,
    DoorRequests doors,
    WorldCommandQueue commands) : IWorldBuildingService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds =>
    [
        WorldCommandKind.PlaceStructure, WorldCommandKind.PlaceStructureBatch, WorldCommandKind.DemolishStructure,
        WorldCommandKind.RepairStructure, WorldCommandKind.UninstallStructure, WorldCommandKind.ToggleDoor, WorldCommandKind.ToggleNoRoof,
    ];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlaceStructureAsync(ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North) =>
        commands.SubmitAsync(WorldCommandKind.PlaceStructure, connectionId, tileX, tileY, structureType, rotation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlaceStructureBatchAsync(ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        return commands.SubmitStructureBatchAsync(WorldCommandKind.PlaceStructureBatch, connectionId, structureType, rotation, tiles);
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDemolishStructureAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.DemolishStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairStructureAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.RepairStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitUninstallStructureAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.UninstallStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitToggleDoorAsync(ulong connectionId, int tileX, int tileY) =>
        commands.SubmitAsync(WorldCommandKind.ToggleDoor, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitToggleNoRoofAsync(ulong connectionId, int tileX, int tileY, bool noRoof) =>
        commands.SubmitTileFlagAsync(WorldCommandKind.ToggleNoRoof, connectionId, tileX, tileY, noRoof);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command)
    {
        ulong player = command.ConnectionId;
        int x = command.TileX;
        int y = command.TileY;
        return command.Kind == WorldCommandKind.PlaceStructure ? placements.TryPlace(player, x, y, command.StructureType, command.Rotation, requireBuildTool: true)
            : command.Kind == WorldCommandKind.PlaceStructureBatch ? this.PlaceBatch(in command)
            : command.Kind == WorldCommandKind.DemolishStructure ? structures.TryDemolish(player, x, y)
            : command.Kind == WorldCommandKind.RepairStructure ? structures.TryRepair(player, x, y)
            : command.Kind == WorldCommandKind.UninstallStructure ? structures.TryUninstall(player, x, y)
            : command.Kind == WorldCommandKind.ToggleDoor ? doors.TryToggle(player, x, y)
            : structures.TryToggleNoRoof(player, x, y, command.Arg0 != 0);
    }

    private WorldMutationOutcome PlaceBatch(in WorldCommand command) => command.Payload is (int X, int Y)[] tiles
        ? placements.TryPlaceBatch(command.ConnectionId, tiles, command.StructureType, command.Rotation, requireBuildTool: true)
        : new WorldMutationOutcome(OpStatus.Invalid, 0);
}
