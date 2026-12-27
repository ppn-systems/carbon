// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers.C2S;

namespace Carbon.Contracts.Adventures.Towers;

/// <summary>What a <see cref="TowerCommand"/> asks for (ADR-095 D7).</summary>
public enum TowerAction : byte
{
    /// <summary>Read the own progress and the weekly rewards at the Tower Keeper.</summary>
    Query = 0,

    /// <summary>Start a run on the named floor.</summary>
    Enter = 1,

    /// <summary>Give up the running run and return to Skyhaven.</summary>
    Leave = 2,

    /// <summary>Claim this week's reward of the milestone on the named floor.</summary>
    Claim = 3,
}
