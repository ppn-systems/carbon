// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Core.Combat;

/// <summary>
/// Something a player just did, reported where the world decides it succeeded. Listeners (achievements) hang off
/// <c>AuthoritativeWorld.OnAchievementDeedLocked</c>; the subject is what it was done to.
/// </summary>
internal enum AchievementDeed : byte
{
    /// <summary>A monster was killed. Subject: archetype id.</summary>
    MonsterKilled,

    /// <summary>A species was killed for the first time. Subject: archetype id.</summary>
    SpeciesDiscovered,

    /// <summary>A boss was killed for the first time. Subject: archetype id.</summary>
    BossDiscovered,

    /// <summary>A biome was entered for the first time. Subject: <c>BiomeKind</c>.</summary>
    BiomeDiscovered,

    /// <summary>An item was held for the first time. Subject: item id.</summary>
    ItemDiscovered,

    /// <summary>Items were crafted. Subject: item id; amount: crafts.</summary>
    ItemCrafted,

    /// <summary>A fish was landed. Subject: item id.</summary>
    FishCaught,

    /// <summary>A structure was built to completion. Subject: <c>StructureKind</c>.</summary>
    StructureBuilt,

    /// <summary>A world prop was broken for its yield. Subject: none.</summary>
    PropHarvested,

    /// <summary>An enhancement succeeded. Subject: item id.</summary>
    ItemEnhanced,

    /// <summary>A gem was set into gear. Subject: item id.</summary>
    GemSocketed,

    /// <summary>A treasure was won. Subject: map tier.</summary>
    TreasureFound,

    /// <summary>A daily bounty was claimed. Subject: none.</summary>
    BountyClaimed,

    /// <summary>A trade with another player completed. Subject: none.</summary>
    TradeCompleted,

    /// <summary>A duel was won. Subject: none.</summary>
    DuelWon,

    /// <summary>A guild war was won on the field. Subject: none.</summary>
    GuildWarWon,

    /// <summary>A base defence battle was won. Subject: none.</summary>
    DefenceWon,

    /// <summary>A world boss was brought down with this player qualified for its reward (ADR-120 D8).</summary>
    WorldBossWon,

    /// <summary>An outpost this player fought at fell with its banner (ADR-205 D6). Subject: <c>OutpostKind</c>.</summary>
    OutpostFreed,

    /// <summary>The story ended with the last answer taken (ADR-223 D6). Subject: the answer to <c>root_fire</c>, 1 or 2.</summary>
    StoryEnded,

    /// <summary>Came down a shaft into the underworld (ADR-227 D1). Subject: none.</summary>
    WentBelow,
}
