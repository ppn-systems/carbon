// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Quests;

/// <summary>What a quest asks for (ADR-107 D3). The names are the <c>quests.json</c> <c>kind</c> values.</summary>
public enum QuestGoalKind : byte
{
    /// <summary>Invalid.</summary>
    None = 0,

    /// <summary>Kill monsters; the target is a <c>monsters.json</c> id.</summary>
    Kill = 1,

    /// <summary>Carry items; the target is an item code.</summary>
    Gather = 2,

    /// <summary>Craft items; the target is an item code.</summary>
    Craft = 3,

    /// <summary>Own a structure; the target is a structure kind name.</summary>
    Build = 4,

    /// <summary>Sleep in a bed; the target is empty for any bed or <c>inn</c> for a bed of a wayfarer inn (ADR-212).</summary>
    Sleep = 5,

    /// <summary>Visit a biome; the target is a biome name.</summary>
    Reach = 6,

    /// <summary>Turn the quest in next to an NPC; the target is an NPC code.</summary>
    Talk = 7,

    /// <summary>Catch fish; no target.</summary>
    Fish = 8,

    /// <summary>Succeed at enhancing gear; no target.</summary>
    Enhance = 9,

    /// <summary>Kill a boss; the target is a boss's monster id, or empty for any boss.</summary>
    Boss = 11,

    /// <summary>Clear a challenge tower floor; the count is the floor, no target. The stored best counts at once.</summary>
    TowerFloor = 12,

    /// <summary>Clear a party rift tier; the count is the tier, no target. The stored best counts at once.</summary>
    RiftTier = 13,

    /// <summary>Earn a share of a scheduled world boss; no target.</summary>
    WorldBoss = 14,

    /// <summary>Set a gem into a socket; no target.</summary>
    Socket = 15,

    /// <summary>Harvest a crop from an own plot; no target.</summary>
    Harvest = 16,

    /// <summary>Tame a pet; no target.</summary>
    Tame = 17,

    /// <summary>Help to free an outpost; no target.</summary>
    Outpost = 18,

    /// <summary>Dig up a buried treasure; no target.</summary>
    Treasure = 19,

    /// <summary>Claim a bounty contract; no target.</summary>
    Bounty = 20,

    /// <summary>Open the chest of a wreck or a sunken temple that the fall of its guards filled; no target.</summary>
    SeaChest = 21,
}
