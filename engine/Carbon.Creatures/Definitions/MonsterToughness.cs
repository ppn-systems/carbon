// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Definitions;

/// <summary>What every monster's health and damage are multiplied by at birth; the rules of a world set it (ADR-202 D3).</summary>
public sealed record MonsterToughness
{
    /// <summary>Gets the monsters as the documents have them.</summary>
    public static MonsterToughness Plain { get; } = new();

    /// <summary>Gets what health is multiplied by.</summary>
    public float Health { get; init; } = 1f;

    /// <summary>Gets what damage is multiplied by.</summary>
    public float Damage { get; init; } = 1f;
}
