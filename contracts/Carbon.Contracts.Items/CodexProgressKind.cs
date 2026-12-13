// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>
/// Kind of live codex discovery or kill counter update carried by <see cref="S2C.CodexProgressSync"/> (ADR-079).
/// </summary>
public enum CodexProgressKind : byte
{
    /// <summary>No update.</summary>
    None = 0,

    /// <summary>Monster kill counter incremented for <c>TargetId</c> (archetype id).</summary>
    MonsterKill = 1,

    /// <summary>Biome discovered for <c>TargetId</c> (<c>(ushort)BiomeKind</c>).</summary>
    BiomeDiscovered = 2,

    /// <summary>Item, food, or equipment discovered for <c>TargetId</c> (item id).</summary>
    ItemDiscovered = 3,
}
