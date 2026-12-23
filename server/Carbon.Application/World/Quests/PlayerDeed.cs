// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Quests;

/// <summary>
/// Something a player just did, reported where its success is decided (<c>AuthoritativeWorld.OnPlayerDeedLocked</c>).
/// The target is what it was done to.
/// </summary>
internal enum PlayerDeed : byte
{
    /// <summary>A monster was killed; the target is its archetype id.</summary>
    Kill,

    /// <summary>Items were crafted; the target is the output item id.</summary>
    Craft,

    /// <summary>A structure was finished; the target is its <c>StructureKind</c>.</summary>
    Build,

    /// <summary>The player lay down in a bed; no target.</summary>
    Sleep,

    /// <summary>The player stands on a new tile; the target is its <c>BiomeKind</c>.</summary>
    Reach,

    /// <summary>A fish was caught; the target is its item id.</summary>
    Fish,

    /// <summary>An enhancement succeeded; the target is the item id.</summary>
    Enhance,
}
