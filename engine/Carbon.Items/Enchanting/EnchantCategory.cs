// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Enchanting;

/// <summary>Budget family of an enchant (ADR-052): each item caps the summed budget of its lines per category.</summary>
public enum EnchantCategory : byte
{
    /// <summary>Damage, speed and on-hit effects.</summary>
    Offense = 0,

    /// <summary>Armor, health and resistances.</summary>
    Defense = 1,

    /// <summary>Gathering, stamina, durability and movement.</summary>
    Utility = 2,
}
