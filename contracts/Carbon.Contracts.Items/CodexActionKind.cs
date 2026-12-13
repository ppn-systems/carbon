// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>
/// Client-initiated action on the character Codex &amp; Cosmetic Wardrobe (ADR-079).
/// </summary>
public enum CodexActionKind : byte
{
    /// <summary>Requests a full <see cref="S2C.CodexStatusSync"/> snapshot.</summary>
    Query = 0,

    /// <summary>Equips, hides, or clears a vanity armor override on one of the 4 armor slots.</summary>
    EquipCosmetic = 1,

    /// <summary>Equips or clears an unlocked Codex title (<c>0</c> = none, <c>1..12</c> = title id).</summary>
    EquipTitle = 2,
}
