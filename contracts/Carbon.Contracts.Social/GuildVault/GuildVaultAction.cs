// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault.C2S;

namespace Carbon.Contracts.Social.GuildVault;

/// <summary>What a <see cref="GuildVaultCommand"/> asks for (ADR-085 D9).</summary>
public enum GuildVaultAction : byte
{
    /// <summary>Open the vault at the guild chest: answered with its status and log.</summary>
    Open = 0,

    /// <summary>Move a bag stack into the vault.</summary>
    Deposit = 1,

    /// <summary>Move a vault stack into the bag.</summary>
    Withdraw = 2,

    /// <summary>Give gold to the guild; the gold is destroyed and counts toward the next level.</summary>
    Donate = 3,
}
