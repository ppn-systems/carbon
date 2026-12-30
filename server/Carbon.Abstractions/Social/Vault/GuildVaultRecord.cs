// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Social.Vault;

/// <summary>A guild's saved level, donated gold and occupied vault slots (ADR-085 D10).</summary>
/// <param name="Level">1-based level.</param>
/// <param name="Donated">Total gold given.</param>
/// <param name="Slots">Occupied slots only.</param>
public sealed record GuildVaultRecord(byte Level, long Donated, IReadOnlyList<GuildVaultSlotRecord> Slots);
