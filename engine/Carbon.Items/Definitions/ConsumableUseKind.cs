// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Definitions;

/// <summary>What using a consumable does, as far as the wait before the next one goes.</summary>
public enum ConsumableUseKind : byte
{
    /// <summary>No wait: a firework has its own, and an item that does nothing starts none.</summary>
    None = 0,

    /// <summary>A potion, an elixir, a recall scroll, a war horn: anything that takes effect at once.</summary>
    Dose = 1,

    /// <summary>A scroll that teaches or raises a skill.</summary>
    SkillScroll = 2,

    /// <summary>The bait offered to a wild monster.</summary>
    TamingTreat = 3,

    /// <summary>A treasure map that starts its search.</summary>
    TreasureMap = 4,
}
