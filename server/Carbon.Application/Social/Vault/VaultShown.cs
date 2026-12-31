// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Social.Vault;
using Carbon.Economy.Vault;

namespace Carbon.Application.Social.Vault;

/// <summary>A vault as one member is shown it; without slots the contents are not shown.</summary>
internal readonly record struct VaultShown(
    IReadOnlyList<GuildVaultSlotRecord>? Slots, GuildVaultProgress Progress, long Donated, byte WithdrawalsLeft);
