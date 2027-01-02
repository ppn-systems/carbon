// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Harvesting;
using Carbon.Maps.Data;
using Carbon.Maps.Props.Growth;

namespace Carbon.Application.World.Props;

/// <summary>Puts what a broken prop yields (<see cref="PropYield"/>) on the ground at its tile. Call under the world lock.</summary>
internal sealed class PropYieldOnGround
{
    private readonly WorldTables _tables;
    private readonly GameplayEntropy _entropy;
    private readonly IWorldClock _clock;
    private readonly GroundLootService _groundLoot;
    private readonly float _tileSize;
    private readonly Func<PlayerState, float> _yieldMultiplier;

    /// <summary>Initializes a new instance of the <see cref="PropYieldOnGround"/> class.</summary>
    /// <param name="tables">The tables as they are when read.</param>
    /// <param name="entropy">The secret keys the rolls are drawn with (ADR-026).</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="groundLoot">Where the stacks are dropped.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="yieldMultiplier">The factor of a harvester's blessing (ADR-126 D11); 1 for none.</param>
    public PropYieldOnGround(
        WorldTables tables,
        GameplayEntropy entropy,
        IWorldClock clock,
        GroundLootService groundLoot,
        float tileSize,
        Func<PlayerState, float> yieldMultiplier)
    {
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _tileSize = tileSize;
        _yieldMultiplier = yieldMultiplier ?? throw new ArgumentNullException(nameof(yieldMultiplier));
    }

    /// <summary>
    /// Drops the yield of <paramref name="prop"/> broken by <paramref name="state"/> and returns it. Broken by nobody, it
    /// gives its yield with no one's bonuses.
    /// </summary>
    public HarvestYield Drop(PlayerState? state, TreeGrowthRules trees, in BrokenProp prop)
    {
        ulong tick = _clock.CurrentTick;
        Harvester harvester = state is null
            ? new(0UL, 0f, 0f, 1f)
            : new(
                state.Session.PlayerNetworkId,
                state.Enchants.Fraction(EnchantEffect.BonusYieldChancePercent),
                state.Enchants.Fraction(EnchantEffect.RareFindChancePercent),
                _yieldMultiplier(state));
        Span<HarvestDrop> drops = stackalloc HarvestDrop[PropYield.MaxDrops];
        HarvestTables harvest = new(_tables.PropHarvest, trees);
        HarvestYield yield = PropYield.Resolve(_tables.ItemRules, in harvest, in prop, in harvester, _entropy.KeyAt(tick), tick, drops);

        Vector2 centre = TileSpace.Middle(prop.TileX, prop.TileY, _tileSize);
        for (int i = 0; i < yield.DropCount; i++)
        {
            ItemSlot item = drops[i].Item;
            _groundLoot.Spawn(centre + drops[i].Offset, in item, fromProp: true);
        }

        return yield;
    }
}
