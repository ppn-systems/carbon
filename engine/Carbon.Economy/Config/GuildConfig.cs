// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Config;

/// <summary>
/// Guild costs (<c>economy.json → guild</c>, ADR-060): the gold a player pays to found a guild, a gold sink charged once
/// the name and tag were accepted. Server-only (ADR-014 D10); the client learns the amount from <c>GuildInfo</c>.
/// </summary>
public sealed record GuildConfig
{
    /// <summary>Gets the gold it costs to found a guild (0 = free).</summary>
    public long CreateGold { get; set; } = 10_000;
}
