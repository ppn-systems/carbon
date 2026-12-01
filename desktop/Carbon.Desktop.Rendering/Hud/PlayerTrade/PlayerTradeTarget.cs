// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Hud.PlayerTrade;

/// <summary>What the cursor is over in the player trade window (ADR-059).</summary>
public enum PlayerTradeTarget : byte
{
    /// <summary>Nothing that reacts.</summary>
    None = 0,

    /// <summary>A bag slot; the index says which.</summary>
    Bag = 1,

    /// <summary>One of my offer slots; the index says which.</summary>
    MyOffer = 2,

    /// <summary>One of the partner's offer slots; the index says which.</summary>
    TheirOffer = 3,

    /// <summary>A gold step chip; the index says which (<see cref="PlayerTradeLayout.GoldSteps"/>, the last clears).</summary>
    GoldChip = 4,

    /// <summary>The Lock / Unlock button.</summary>
    Lock = 5,

    /// <summary>The Confirm button.</summary>
    Confirm = 6,

    /// <summary>The Cancel button (and the close cross).</summary>
    Cancel = 7,
}
