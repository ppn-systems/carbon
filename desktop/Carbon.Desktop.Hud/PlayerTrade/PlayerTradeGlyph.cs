// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.PlayerTrade;

/// <summary>The pixel icons of the player trade UI (ADR-059): the window speaks in icons, not sentences.</summary>
public enum PlayerTradeGlyph : byte
{
    /// <summary>Two arrows swapping: trade.</summary>
    Trade = 0,

    /// <summary>A closed padlock: locked.</summary>
    Lock = 1,

    /// <summary>A check mark: confirm / accept.</summary>
    Check = 2,

    /// <summary>A cross: cancel / decline.</summary>
    Cross = 3,

    /// <summary>A speech bubble: whisper (placeholder).</summary>
    Whisper = 4,

    /// <summary>A person with a plus: add friend (placeholder).</summary>
    Friend = 5,

    /// <summary>A shield: guild invite (placeholder).</summary>
    Guild = 6,

    /// <summary>A gold coin.</summary>
    Coin = 7,

    /// <summary>An open padlock: unlocked.</summary>
    Unlock = 8,

    /// <summary>Two crossed swords: duel (ADR-084).</summary>
    Duel = 9,

    /// <summary>Two people: party invite (ADR-101).</summary>
    Party = 10,
}
