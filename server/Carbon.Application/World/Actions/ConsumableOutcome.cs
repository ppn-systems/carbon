// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Actions;

/// <summary>What came of taking a consumable.</summary>
internal enum ConsumableOutcome
{
    /// <summary>It did its work and is used up.</summary>
    Done,

    /// <summary>What it asks for is not there: it stays in the bag, and the press is spent on it.</summary>
    Refused,

    /// <summary>It had nothing to give: it stays in the bag, and the press goes on as one with any item.</summary>
    Nothing,
}
