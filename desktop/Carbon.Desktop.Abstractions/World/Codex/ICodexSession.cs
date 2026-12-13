// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Codex;

/// <summary>
/// Client-side command port for the Codex &amp; Cosmetic Wardrobe (ADR-079).
/// </summary>
public interface ICodexSession
{
    /// <summary>Requests a full Codex &amp; Wardrobe snapshot from the server.</summary>
    bool TryQuery();

    /// <summary>Equips, hides (<c>0xFFFF</c>), or clears (<c>0</c>) a cosmetic armor slot (<c>0..3</c>).</summary>
    bool TryEquipCosmetic(byte slotIndex, ushort targetItemId);

    /// <summary>Equips or clears (<c>0</c>) an unlocked Codex title (<c>1..12</c>).</summary>
    bool TryEquipTitle(ushort titleId);
}
