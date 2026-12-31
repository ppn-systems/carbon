// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>The levels a pet is drawn larger from (ADR-104): in the world and on the stage of its window.</summary>
public static class PetSizes
{
    /// <summary>The number of sizes.</summary>
    public const int Count = 3;

    /// <summary>Gets the size of a pet of <paramref name="level"/>, from 0 for a young one.</summary>
    public static int StepOf(int level) => level >= 20 ? 2 : level >= 10 ? 1 : 0;
}
