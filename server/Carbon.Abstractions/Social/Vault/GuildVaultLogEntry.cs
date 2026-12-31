// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.GuildVault;

namespace Carbon.Abstractions.Social.Vault;

/// <summary>One vault log line (ADR-085 D6).</summary>
/// <param name="CharacterId">Who did it.</param>
/// <param name="CharacterName">Their name then.</param>
/// <param name="Kind">What they did.</param>
/// <param name="ItemId">Item moved; 0 for a donation.</param>
/// <param name="Amount">Units moved, or gold donated.</param>
/// <param name="AtUnixMs">When, in Unix milliseconds.</param>
public sealed record GuildVaultLogEntry(Guid CharacterId, string CharacterName, GuildVaultLogKind Kind, ushort ItemId, long Amount, long AtUnixMs);
