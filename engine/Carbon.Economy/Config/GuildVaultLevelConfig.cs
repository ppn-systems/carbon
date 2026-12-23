// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Config;

/// <summary>One guild level (<c>economy.json → guild.vaultLevels</c>, ADR-085 D1).</summary>
public sealed record GuildVaultLevelConfig
{
    /// <summary>Gets the gold needed on top of the previous level.</summary>
    public long Gold { get; set; }

    /// <summary>Gets the vault slots at this level.</summary>
    public int Slots { get; set; }
}
