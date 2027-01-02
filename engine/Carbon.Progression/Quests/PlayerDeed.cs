// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Quests;

/// <summary>
/// Something a player just did, reported where its success is decided. The target is what it was done to.
/// </summary>
public enum PlayerDeed : byte
{
    /// <summary>A monster was killed; the target is its archetype id.</summary>
    Kill,

    /// <summary>Items were crafted; the target is the output item id.</summary>
    Craft,

    /// <summary>A structure was finished; the target is its <c>StructureKind</c>.</summary>
    Build,

    /// <summary>The player lay down in a bed; the target is <see cref="QuestGoalRules.InnBed"/> for a bed of an inn, else 0.</summary>
    Sleep,

    /// <summary>The player stands on a new tile; the target is its <c>BiomeKind</c>.</summary>
    Reach,

    /// <summary>A fish was caught; the target is its item id.</summary>
    Fish,

    /// <summary>An enhancement succeeded; the target is the item id.</summary>
    Enhance,

    /// <summary>A challenge tower floor was cleared; the count is the floor.</summary>
    TowerFloor,

    /// <summary>A party rift was cleared; the count is the tier.</summary>
    RiftTier,

    /// <summary>A share of the scheduled world boss was paid; the target is its archetype id.</summary>
    WorldBoss,

    /// <summary>A gem was set into a socket; no target.</summary>
    Socket,

    /// <summary>A crop was taken from the player's own plot; no target.</summary>
    Harvest,

    /// <summary>A monster was tamed; no target.</summary>
    Tame,

    /// <summary>The player was told of the fall of an outpost they fought for; no target.</summary>
    Outpost,

    /// <summary>A buried treasure was won; no target.</summary>
    Treasure,

    /// <summary>A bounty contract was paid; no target.</summary>
    Bounty,

    /// <summary>A sea chest filled by the fall of its guards was opened for the first time since; no target.</summary>
    SeaChest,
}
