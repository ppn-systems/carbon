// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Rifts;

/// <summary>The ten rules a rift run draws two of (ADR-106 D5). Numbers are on the wire: never reuse one.</summary>
public enum RiftModifier : byte
{
    /// <summary>No rule.</summary>
    None = 0,

    /// <summary>A monster explodes when it dies.</summary>
    Volatile = 1,

    /// <summary>The boss has bodyguards.</summary>
    Bodyguards = 2,

    /// <summary>Poison pools lie on the floor.</summary>
    ToxicFloor = 3,

    /// <summary>Monsters move faster.</summary>
    Swift = 4,

    /// <summary>Players are healed less.</summary>
    Withering = 5,

    /// <summary>Monsters hit harder.</summary>
    Frenzied = 6,

    /// <summary>Monsters have more health.</summary>
    Fortified = 7,

    /// <summary>Monsters regain health.</summary>
    Regenerating = 8,

    /// <summary>A monster's hit heals it.</summary>
    Vampiric = 9,

    /// <summary>Rooms hold more monsters.</summary>
    Swarming = 10,
}
