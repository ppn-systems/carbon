// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Abstractions.World.Snapshots.Combat;

/// <summary>One player's view of its guild war, as sent in <c>GuildWarChangedEvent</c>.</summary>
public readonly record struct GuildWarStatusSnapshot(
    GuildWarPhase Phase,
    GuildWarResult Result,
    string OpponentName,
    string OpponentTag,
    bool Incoming,
    bool SignedUp,
    byte Arena,
    byte Side,
    byte OwnCount,
    byte EnemyCount,
    ushort OwnScore,
    ushort EnemyScore,
    GuildWarFlagOwner CentreFlag,
    GuildWarFlagOwner NorthFlag,
    GuildWarFlagOwner SouthFlag,
    uint TimeLeftMs,
    uint RespawnMs,
    ushort Renown);
