// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Codex.S2C;

namespace Carbon.Contracts.Adventures.Codex;

/// <summary>
/// Kind of live codex discovery or kill counter update carried by <see cref="CodexProgressedEvent"/> (ADR-079).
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

    /// <summary>A heavier fish than before of <c>TargetId</c> (item id); the count is its weight in grams (ADR-209).</summary>
    FishRecord = 4,
}
