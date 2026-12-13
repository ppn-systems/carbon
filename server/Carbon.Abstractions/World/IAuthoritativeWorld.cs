// Copyright (c) 2026 PPN Systems. All rights reserved.


using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;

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
    /// <summary>Executes a daily bounty board query, accept, claim, or abandon request (ADR-077).</summary>
    ValueTask<(OpStatus Status, int DayNumber, BountyContractEntry[] Entries)> SubmitBountyActionAsync(
        ulong connectionId,
        BountyBoardAction action,
        CancellationToken ct = default) =>
        ValueTask.FromResult<(OpStatus, int, BountyContractEntry[])>((OpStatus.NotFound, 0, []));
}
