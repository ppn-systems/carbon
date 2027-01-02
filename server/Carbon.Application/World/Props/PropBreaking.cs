// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Items.Harvesting;
using Carbon.Maps.Data;

namespace Carbon.Application.World.Props;

/// <summary>
/// The step "a prop has broken", whatever broke it: counts the harvest, leaves what stands of a felled tree, puts the
/// yield on the ground and grants its experience. A motherlode breaks in stages and does not come here (ADR-194 D8).
/// Called only under the world lock.
/// </summary>
internal sealed class PropBreaking
{
    private readonly PropDamage _damage;
    private readonly WorldTables _tables;
    private readonly PropHarvestReward _reward;
    private readonly PropYieldOnGround _yield;
    private readonly IGreatRocks _greatRocks;

    /// <summary>Initializes a new instance of the <see cref="PropBreaking"/> class.</summary>
    /// <param name="damage">Leaves what stands of a felled tree.</param>
    /// <param name="tables">The tables as they are when read.</param>
    /// <param name="reward">What breaking brings the one who did it.</param>
    /// <param name="yield">Drops what the prop yields.</param>
    /// <param name="greatRocks">What a great rock holds besides.</param>
    public PropBreaking(PropDamage damage, WorldTables tables, PropHarvestReward reward, PropYieldOnGround yield, IGreatRocks greatRocks)
    {
        _greatRocks = greatRocks ?? throw new ArgumentNullException(nameof(greatRocks));
        _damage = damage ?? throw new ArgumentNullException(nameof(damage));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _reward = reward ?? throw new ArgumentNullException(nameof(reward));
        _yield = yield ?? throw new ArgumentNullException(nameof(yield));
    }

    /// <summary>
    /// The prop on the tile has just lost its last durability, with the damage that broke it already done. A prop that did
    /// not stand before that damage brings nothing, so one pays once whoever calls. Returns what stands on the tile now.
    /// </summary>
    /// <param name="breaker">Who broke it; <see langword="null"/> when they are gone, so nobody is credited.</param>
    /// <param name="tileX">The prop's tile.</param>
    /// <param name="tileY">The prop's tile.</param>
    /// <param name="before">The prop as it stood before that damage.</param>
    /// <param name="broken">The prop after it.</param>
    public MapProp Broke(PlayerState? breaker, int tileX, int tileY, in MapProp before, in MapProp broken)
    {
        if (before.Destructibility.IsDestroyed)
        {
            return broken;
        }

        BrokenProp prop = new(before.Type, before.GrowthStage, tileX, tileY);
        if (breaker is not null)
        {
            _reward.Broke(breaker, in prop);
        }

        MapProp standing = MapProp.IsTree(before.Type) ? _damage.LeaveWhatStands(tileX, tileY, in before, in broken) : broken;
        HarvestYield yield = _yield.Drop(breaker, _tables.PropRegrowth.Trees, in prop);
        if (breaker is not null)
        {
            _reward.Earn(breaker, yield.Experience);
        }

        if (before.Type == MapPropKind.GreatRock)
        {
            _greatRocks.Opened(breaker, tileX, tileY);
        }

        return standing;
    }
}
