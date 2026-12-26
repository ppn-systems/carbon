// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>What a recipe can do for the local player now: station reach, fee and how many crafts, or what stops the first.</summary>
internal readonly record struct CraftOutlook(CraftPlan Plan, bool InReach, long Fee, bool FeeKnown)
{
    /// <summary>Gets whether a craft can be made now.</summary>
    public bool CanCraft => this.Plan.Block == CraftBlock.None;
}
