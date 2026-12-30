// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Farming.Plots;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Farming;

/// <summary>A world without fields: no new plot or sprinkler anywhere in it.</summary>
internal sealed class NoFarmland
{
    private readonly OwnerNotices _notices;

    public NoFarmland(OwnerNotices notices) => _notices = notices;

    public BuildOutcomeCode Refuse(ulong ownerId)
    {
        _notices.Tell(ownerId, SystemNoticeKind.FarmGroundUnsuitable);
        return BuildOutcomeCode.InsufficientAffordance;
    }
}
