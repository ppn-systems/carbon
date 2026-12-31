// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Economy.PlayerTrade;

/// <summary>The pixel icons of the player trade UI (ADR-059): the window speaks in icons, not sentences.</summary>
public enum PlayerTradeGlyph : byte
{
    /// <summary>Two arrows swapping: trade.</summary>
    Trade = 0,

    /// <summary>A check mark: confirm / accept.</summary>
    Check = 1,

    /// <summary>A cross: cancel / decline.</summary>
    Cross = 2,

    /// <summary>A speech bubble: whisper (placeholder).</summary>
    Whisper = 3,

    /// <summary>A person with a plus: add friend (placeholder).</summary>
    Friend = 4,

    /// <summary>A shield: guild invite (placeholder).</summary>
    Guild = 5,

    /// <summary>Two crossed swords: duel (ADR-084).</summary>
    Duel = 6,

    /// <summary>Two people: party invite (ADR-101).</summary>
    Party = 7,

    /// <summary>A flag held up: give the duel up (ADR-084).</summary>
    Surrender = 8,
}
