// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Catalog.Tools;

/// <summary>
/// Target domain classification used to evaluate tool/weapon appropriateness, damage scaling, and blade wear.
/// </summary>
public enum ToolTargetKind : byte
{
    /// <summary>Live combat target (monster or PvP adversary).</summary>
    Combat = 0,

    /// <summary>Botanical world prop (trees, bushes, cacti, mushrooms).</summary>
    Flora = 1,

    /// <summary>Mineral or rock formation (boulders, ore veins, crystals).</summary>
    Mineral = 2,
}
