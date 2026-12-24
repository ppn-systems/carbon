// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat;

/// <summary>Protection after standing up, and the stay of a player who quits in a fight (ADR-124).</summary>
public static class FairFightRules
{
    /// <summary>Seconds of protection after a paid revive.</summary>
    public const int ReviveProtectionSeconds = 5;

    /// <summary>Seconds of protection after standing up in a guild war.</summary>
    public const int WarProtectionSeconds = 4;

    /// <summary>Seconds a player who quits in combat stays in the world.</summary>
    public const int LingerSeconds = 10;
}
