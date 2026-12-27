// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Progression;

namespace Carbon.Application.World.Bounties;

/// <summary>A bounty pays no more gold than the stage of the claimant allows.</summary>
internal sealed class BountyGoldCap(WorldTables tables, CharacterProgressionService progression)
{
    public long Of(ulong power) =>
        tables.Bounty?.GetGoldCap(progression.Config.StagePower.GetEquivalentStage(power)) ?? long.MaxValue;

    public bool AllowsTickets(ulong power) =>
        tables.Bounty is not { } bounty || progression.Config.StagePower.GetEquivalentStage(power) >= bounty.MinTicketStage;
}
