// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Presence;

/// <summary>What a player is seen to do (ADR-135). It is a picture only: no rule reads it.</summary>
public enum PlayerAct : byte
{
    /// <summary>Nothing to show.</summary>
    None = 0,

    /// <summary>A swing of the weapon, the tool or the fist.</summary>
    Swing = 1,

    /// <summary>Eating a meal.</summary>
    Eat = 2,

    /// <summary>Drinking a dose.</summary>
    Drink = 3,

    /// <summary>Reaching for a door, gate, chest, furnace, station or switch.</summary>
    Reach = 4,

    /// <summary>Building, repairing or upgrading with a hammer.</summary>
    Hammer = 5,

    /// <summary>Taking a structure down.</summary>
    Fell = 6,

    /// <summary>Making a plot with the hoe.</summary>
    Till = 7,

    /// <summary>Sowing a seed or planting a sapling.</summary>
    Sow = 8,

    /// <summary>Pouring water on a plot.</summary>
    Pour = 9,

    /// <summary>Bending to the ground: reaping a crop, picking something up or setting a charge down.</summary>
    Pluck = 10,

    /// <summary>Digging for a treasure.</summary>
    Dig = 11,

    /// <summary>Kneeling to pray.</summary>
    Kneel = 12,
}
