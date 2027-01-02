// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Economy.Config;

namespace Carbon.Application.World.Bounties;

/// <summary>A bounty pays no more gold than the claimant's stage and the contract's rank allow (ADR-224 D1).</summary>
internal sealed class BountyGoldCap(WorldTables tables, DerivedStats derived)
{
    /// <summary>Gets the world's bounty limits; none in a world without an economy.</summary>
    public BountyConfig? Limits => tables.Bounty;

    public int StageOf(ulong power) => derived.Config.StagePower.GetEquivalentStage(power);

    public long Of(ulong power, int slot) => tables.Bounty?.GetGoldCap(this.StageOf(power), slot) ?? long.MaxValue;
}
