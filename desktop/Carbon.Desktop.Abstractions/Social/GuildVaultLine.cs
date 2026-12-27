// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault;

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>One line of the guild vault log (ADR-085 D6).</summary>
/// <param name="Name">Who did it.</param>
/// <param name="Kind">What was done.</param>
/// <param name="ItemId">Item moved; 0 for a donation.</param>
/// <param name="Amount">Units moved, or gold donated.</param>
/// <param name="UnixSeconds">When it happened.</param>
public readonly record struct GuildVaultLine(string Name, GuildVaultLogKind Kind, uint ItemId, long Amount, long UnixSeconds);
