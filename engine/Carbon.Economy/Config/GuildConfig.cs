// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Vault;

namespace Carbon.Economy.Config;

/// <summary>
/// Guild costs (<c>economy.json → guild</c>, ADR-060): the gold a player pays to found a guild, a gold sink charged once
/// the name and tag were accepted. Server-only (ADR-014 D10); the client learns the amount from <c>GuildChangedEvent</c>.
/// </summary>
public sealed record GuildConfig
{
    /// <summary>Gets the gold it costs to found a guild (0 = free).</summary>
    public long CreateGold { get; set; } = 10_000;

    /// <summary>Gets the guild levels, lowest first: the gold each needs on top of the previous one and its vault slots.</summary>
    public GuildVaultLevelConfig[] VaultLevels { get; set; } =
    [
        new() { Gold = 0, Slots = 18 },
        new() { Gold = 10_000, Slots = 27 },
        new() { Gold = 25_000, Slots = 36 },
        new() { Gold = 60_000, Slots = 45 },
        new() { Gold = 150_000, Slots = 54 },
    ];

    /// <summary>Gets how many stacks a member below officer may withdraw per UTC day.</summary>
    public int MemberWithdrawalsPerDay { get; set; } = 5;

    /// <summary>Gets how long after joining a member below officer may first withdraw, in hours.</summary>
    public int MemberWithdrawWaitHours { get; set; } = 24;

    internal bool IsVaultValid()
    {
        if (this.VaultLevels is not { Length: > 0 and <= byte.MaxValue } || this.VaultLevels[0].Gold != 0 ||
            this.MemberWithdrawalsPerDay is < 0 or >= byte.MaxValue || this.MemberWithdrawWaitHours < 0)
        {
            return false;
        }

        for (int i = 0; i < this.VaultLevels.Length; i++)
        {
            GuildVaultLevelConfig level = this.VaultLevels[i];
            if (level.Slots != GuildVaultRules.Rooms(i + 1) || (i > 0 && level.Gold < 1))
            {
                return false;
            }
        }

        return true;
    }
}
