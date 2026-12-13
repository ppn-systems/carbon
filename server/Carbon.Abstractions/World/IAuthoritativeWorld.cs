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
    IWorldSimulationLoop;
