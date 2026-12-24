// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.WorldBoss;

/// <summary>A boss that can appear and its own material.</summary>
public sealed class WorldBossSpecies
{
    /// <summary>Monster id in <c>monsters.json</c>.</summary>
    public string Monster { get; init; } = string.Empty;

    /// <summary>Item code of its material.</summary>
    public string Material { get; init; } = string.Empty;

    /// <summary>Item code of its signature piece.</summary>
    public string Signature { get; init; } = string.Empty;
}
