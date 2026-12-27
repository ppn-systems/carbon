// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Config;

/// <summary>Daily bounty tunables (<c>economy.json → bounty</c>). Server-only.</summary>
public sealed record BountyConfig
{
    /// <summary>Gets the most gold a claim pays for each stage of the claimer.</summary>
    public long GoldPerStage { get; set; } = 10;

    /// <summary>Gets the first equivalent stage at which daily bounties issue lucky spin tickets instead of gold (ADR-195).</summary>
    public int MinTicketStage { get; set; } = 35;

    /// <summary>Gets the most gold a claim pays a character of <paramref name="stage"/>.</summary>
    public long GetGoldCap(int stage) => this.GoldPerStage * System.Math.Max(1, stage);
}
