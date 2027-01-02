// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Achievements;

/// <summary>
/// What an achievement counts (ADR-108 D1). The number is the index on the wire and the name is the key in the saved
/// record and in <c>achievements.json</c>: append only, never rename or reuse.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<AchievementCounter>))]
public enum AchievementCounter : byte
{
    /// <summary>Monsters killed.</summary>
    MonsterKills = 0,

    /// <summary>Different bosses killed.</summary>
    BossKinds = 1,

    /// <summary>Different monster species killed.</summary>
    SpeciesKinds = 2,

    /// <summary>Biomes discovered.</summary>
    Biomes = 3,

    /// <summary>Different items discovered.</summary>
    ItemsSeen = 4,

    /// <summary>Highest character stage reached.</summary>
    PowerStage = 5,

    /// <summary>Highest challenge tower floor cleared.</summary>
    TowerFloor = 6,

    /// <summary>Treasure hunts finished.</summary>
    Treasures = 7,

    /// <summary>Items crafted.</summary>
    Crafted = 8,

    /// <summary>Structures placed.</summary>
    Built = 9,

    /// <summary>Successful enhancements.</summary>
    Enhanced = 10,

    /// <summary>Gems set into gear.</summary>
    Socketed = 11,

    /// <summary>Fish landed.</summary>
    Fished = 12,

    /// <summary>World props harvested.</summary>
    Harvested = 13,

    /// <summary>Daily bounties claimed.</summary>
    Bounties = 14,

    /// <summary>Most friends held at once.</summary>
    Friends = 15,

    /// <summary>Whether the character has been in a guild.</summary>
    GuildJoined = 16,

    /// <summary>Trades completed with another player.</summary>
    Trades = 17,

    /// <summary>Guild wars won on the field.</summary>
    WarWins = 18,

    /// <summary>Duels won.</summary>
    DuelsWon = 19,

    /// <summary>Base defence battles won.</summary>
    DefencesWon = 20,

    /// <summary>Highest rift tier cleared (ADR-120).</summary>
    RiftTier = 21,

    /// <summary>World boss kills the character qualified for.</summary>
    WorldBossWins = 22,

    /// <summary>The story ended with the city kept in the clouds (ADR-223 D6).</summary>
    FireKept = 23,

    /// <summary>The story ended with the fire given back to the land (ADR-223 D6).</summary>
    FireReturned = 24,

    /// <summary>Climbs down a shaft into the underworld (ADR-227 D1).</summary>
    Descents = 25,

    /// <summary>Most regions of the underworld discovered (ADR-227 D6).</summary>
    DeepRegions = 26,

    /// <summary>Times the one that follows was slain (ADR-231 D6).</summary>
    StalkersSlain = 28,
}
