// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Worlds;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>The worlds players are sent into and out of by a keeper or a challenge; no airship flies there.</summary>
public static class ArenaWorlds
{
    /// <summary>Gets whether <paramref name="worldId"/> is the tower (ADR-095), the rift (ADR-106) or the warfield (ADR-088).</summary>
    public static bool Contains(string? worldId) =>
        string.Equals(worldId, WorldGeneratorKinds.Tower, StringComparison.Ordinal) ||
        string.Equals(worldId, WorldGeneratorKinds.Rift, StringComparison.Ordinal) ||
        string.Equals(worldId, WorldGeneratorKinds.Warfield, StringComparison.Ordinal);
}
