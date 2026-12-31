// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Identity;

namespace Carbon.Abstractions.Social.Vault;

/// <summary>Everything one vault operation changes, saved in one transaction (ADR-085 D5).</summary>
/// <param name="OperationId">Unique id; tells a lost commit answer apart from a failed commit.</param>
/// <param name="GuildId">The guild.</param>
/// <param name="Character">The acting character as it is after the operation (bag and wallet).</param>
/// <param name="Slots">Changed vault slots.</param>
/// <param name="Level">Guild level after the operation.</param>
/// <param name="Donated">Total donated gold after the operation.</param>
/// <param name="Entry">The log line.</param>
/// <param name="DayStartUnixMs">Start of the current UTC day: older lines beyond the newest hundred are dropped.</param>
public sealed record GuildVaultCommit(
    Guid OperationId,
    Guid GuildId,
    CharacterRecord Character,
    IReadOnlyList<GuildVaultSlotRecord> Slots,
    byte Level,
    long Donated,
    GuildVaultLogEntry Entry,
    long DayStartUnixMs);
