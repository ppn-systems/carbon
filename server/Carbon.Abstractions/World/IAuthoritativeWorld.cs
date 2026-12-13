// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Admin;

namespace Carbon.Abstractions.World;

/// <summary>
/// Composite authoritative game world gateway uniting the role-segregated session, input, inventory,
/// map, and simulation-loop ports (ISP / DIP).
/// </summary>
public interface IAuthoritativeWorld :
    IWorldSessionGateway,
    IWorldEntityCommandService,
    IWorldInventoryService,
    IWorldMapService,
    IWorldVisibilityService,
    IWorldAdminService,
    IWorldSimulationLoop
{
    /// <summary>
    /// Enforces singleplayer game-mode policy when Allow Cheats or the active singleplayer mode changes live (ADR-078).
    /// </summary>
    Carbon.Contracts.Common.OpStatus EnforceSingleplayerGameModePolicy(
        bool allowCheats,
        Carbon.Contracts.Common.GameMode defaultMode,
        Carbon.Contracts.Common.GameMode? requestedMode = null) => Carbon.Contracts.Common.OpStatus.Ok;
}
