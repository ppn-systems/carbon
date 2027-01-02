// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Definitions;

/// <summary>The keeper of the Root Fire, as server and client both know the boss.</summary>
public static class RootFireKeeper
{
    /// <summary>Monster archetype in <c>monsters.json</c>.</summary>
    public const ushort ArchetypeId = 154;

    /// <summary>
    /// How far its yard reaches from the middle of its lair, each way, in tiles. It notices nobody farther off and follows
    /// nobody out of it, so whatever stands round a lair has this much to leave to the fight.
    /// </summary>
    public const int YardTiles = 10;
}
