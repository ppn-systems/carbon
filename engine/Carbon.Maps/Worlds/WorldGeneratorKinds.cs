// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Worlds;

/// <summary>The generator kinds a world of <c>worlds.json</c> may name, compared without regard to case. No other is taken.</summary>
public static class WorldGeneratorKinds
{
    /// <summary>Generator kind identifier for the surface grown from the noise of a seed.</summary>
    public const string Procedural = "procedural";

    /// <summary>Generator kind identifier for the hand-crafted Skyhaven hub.</summary>
    public const string Skyhaven = "skyhaven";

    /// <summary>Generator kind identifier for procedural subterranean cavern maps.</summary>
    public const string Cavern = "cavern";

    /// <summary>Generator kind identifier for the land under the mines (ADR-227).</summary>
    public const string Underworld = "underworld";

    /// <summary>Generator kind identifier for the challenge tower arenas (ADR-095).</summary>
    public const string Tower = "tower";

    /// <summary>Generator kind identifier for the party rift rooms (ADR-106).</summary>
    public const string Rift = "rift";

    /// <summary>Generator kind identifier for the guild war battlefield (ADR-097).</summary>
    public const string Warfield = "warfield";

    /// <summary>Gets every kind there is; <c>WorldGeneratorFactory</c> builds each.</summary>
    public static IReadOnlyList<string> All { get; } = [Procedural, Skyhaven, Cavern, Underworld, Tower, Rift, Warfield];

    /// <summary>Gets whether there is a generator of this kind.</summary>
    public static bool IsKnown(string kind)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (string.Equals(kind, All[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether a world of this generator lies under the ground of another world (ADR-227).</summary>
    public static bool IsUnderground(string kind) =>
        string.Equals(kind, Cavern, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(kind, Underworld, StringComparison.OrdinalIgnoreCase);
}
