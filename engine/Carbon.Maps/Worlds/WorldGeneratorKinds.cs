// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Worlds;

/// <summary>
/// The generator kinds a world of <c>worlds.json</c> may name. Every kind that is none of these is the procedural surface.
/// </summary>
public static class WorldGeneratorKinds
{
    /// <summary>Generator kind identifier for the hand-crafted Skyhaven hub.</summary>
    public const string Skyhaven = "skyhaven";

    /// <summary>Generator kind identifier for procedural subterranean cavern maps.</summary>
    public const string Cavern = "cavern";

    /// <summary>Generator kind identifier for the challenge tower arenas (ADR-095).</summary>
    public const string Tower = "tower";

    /// <summary>Generator kind identifier for the party rift rooms (ADR-106).</summary>
    public const string Rift = "rift";

    /// <summary>Generator kind identifier for the guild war battlefield (ADR-097).</summary>
    public const string Warfield = "warfield";
}
