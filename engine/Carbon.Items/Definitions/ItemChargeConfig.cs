// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Definitions;

/// <summary>What a charge does when it is set down and goes off (ADR-228 D5 to D7, ADR-229), as <c>items.json</c> gives it.</summary>
public sealed class ItemChargeConfig
{
    /// <summary>Gets or sets how long it burns, from being set down to the blast.</summary>
    public float BurnSeconds { get; set; }

    /// <summary>Gets or sets how far from the hero it can be set down, to the centre of the tile, in tiles.</summary>
    public float SetDownTiles { get; set; }

    /// <summary>Gets or sets the radius of the blast in tiles.</summary>
    public float ReachTiles { get; set; }

    /// <summary>Gets or sets the durability it takes from rock and ore.</summary>
    public float RockDamage { get; set; }

    /// <summary>Gets or sets the highest harvest tier it breaks.</summary>
    public byte RockTier { get; set; }

    /// <summary>Gets or sets the damage of its blow on a monster, before the monster's armor.</summary>
    public float MonsterDamage { get; set; }

    /// <summary>Gets or sets the share of full health it takes from the one who set it (<c>0..1</c>).</summary>
    public float SelfHarmShare { get; set; }
}
