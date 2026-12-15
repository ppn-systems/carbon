// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.LuckyWheel;

/// <summary>Classifies the prize granted by a single Lucky Wheel wedge (ADR-082).</summary>
public enum LuckyWheelRewardKind : byte
{
    /// <summary>Grants units of an item from <c>items.json</c> into the player's backpack.</summary>
    Item = 0,

    /// <summary>Credits Gold directly into the player's <c>Wallet</c>.</summary>
    Gold = 1,

    /// <summary>Credits Diamonds directly into the player's <c>Wallet</c>.</summary>
    Diamond = 2,
}
