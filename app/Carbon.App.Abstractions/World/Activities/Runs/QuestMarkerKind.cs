// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Abstractions.World.Activities.Runs;

/// <summary>What a quest mark stands for (ADR-122 D3).</summary>
public enum QuestMarkerKind : byte
{
    /// <summary>The NPC to talk to.</summary>
    Npc = 0,

    /// <summary>An area of a biome, not a point in it.</summary>
    Area = 1,

    /// <summary>A cave entrance.</summary>
    Cave = 2,

    /// <summary>The way to the Overworld, where the goal is.</summary>
    Portal = 3,

    /// <summary>A village, where a bounty is taken.</summary>
    Village = 4,
}
