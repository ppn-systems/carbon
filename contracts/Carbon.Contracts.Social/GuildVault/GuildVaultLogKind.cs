// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social.GuildVault;

/// <summary>What one line of the vault log records (ADR-085 D6). Values are stored; append only.</summary>
public enum GuildVaultLogKind : byte
{
    /// <summary>A stack was deposited.</summary>
    Deposit = 1,

    /// <summary>A stack was withdrawn.</summary>
    Withdraw = 2,

    /// <summary>Gold was donated.</summary>
    Donate = 3,
}
