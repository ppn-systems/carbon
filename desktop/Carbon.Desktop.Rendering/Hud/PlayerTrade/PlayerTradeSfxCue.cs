// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Hud.PlayerTrade;

/// <summary>A moment of player-to-player trade the client voices (ADR-059 D10).</summary>
public enum PlayerTradeSfxCue : byte
{
    /// <summary>A new trade request arrived.</summary>
    Invite = 0,

    /// <summary>A trade button was pressed (Lock, Unlock, Confirm).</summary>
    Button = 1,

    /// <summary>The swap went through.</summary>
    Completed = 2,

    /// <summary>The trade or request ended without a swap.</summary>
    Ended = 3,
}
