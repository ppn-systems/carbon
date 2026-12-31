// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Props;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Harvesting;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Gives one of the crew their share of a stage that broke (ADR-194 D8): into the bag, at their feet what does not fit,
/// with the experience of as many veins. Call under the world lock.
/// </summary>
internal sealed class MotherlodePayout(
    WorldSimulation simulation,
    WorldTables tables,
    GameplayEntropy entropy,
    IWorldClock clock,
    RewardDelivery delivery,
    GroundLootService groundLoot,
    PropHarvestReward reward)
{
    private Func<PlayerState, float>? _blessing;

    /// <summary>Takes the factor of a harvester's blessing (ADR-126 D11).</summary>
    public void UseBlessing(Func<PlayerState, float> blessing) => _blessing = blessing;

    /// <summary>Pays one share of <paramref name="ore"/> to <paramref name="state"/>.</summary>
    /// <param name="state">Who gets it.</param>
    /// <param name="ore">The vein the lode is made of.</param>
    /// <param name="tileX">The lode's tile.</param>
    /// <param name="tileY">The lode's tile.</param>
    /// <param name="stage">Which stage broke, from 1.</param>
    public void Pay(PlayerState state, MapPropKind ore, int tileX, int tileY, int stage)
    {
        if (tables.Treasure?.Settings.Motherlode is not { } rules)
        {
            return;
        }

        ulong tick = clock.CurrentTick;
        ulong lode = ((ulong)(uint)tileX << 34) ^ ((ulong)(uint)tileY << 2) ^ (uint)stage;
        Harvester harvester = new(
            state.Session.PlayerNetworkId,
            state.Enchants.Fraction(EnchantEffect.BonusYieldChancePercent),
            state.Enchants.Fraction(EnchantEffect.RareFindChancePercent),
            _blessing?.Invoke(state) ?? 1f);
        Span<HarvestDrop> drops = stackalloc HarvestDrop[MotherlodeShare.MaxDrops];
        HarvestYield share = MotherlodeShare.Resolve(
            tables.ItemRules, tables.PropHarvest, ore, rules.ShareVeins,
            in harvester, entropy.KeyAt(tick), tick, lode, drops);

        BrokenProp broken = new(MapPropKind.Motherlode, TreeGrowthStage.Mature, tileX, tileY);
        reward.Broke(state, in broken);
        this.Hand(state, drops[..share.DropCount]);
        reward.Earn(state, share.Experience);
    }

    private void Hand(PlayerState state, ReadOnlySpan<HarvestDrop> drops)
    {
        Span<ItemSlot> stacks = stackalloc ItemSlot[drops.Length];
        Span<ItemSlot> rest = stackalloc ItemSlot[drops.Length];
        for (int i = 0; i < drops.Length; i++)
        {
            stacks[i] = drops[i].Item;
        }

        _ = delivery.GiveWhatFits(state, stacks, rest);
        if (!simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        Vector2 feet = simulation.Entities.GetTransform(state.Entity).Position;
        for (int i = 0; i < rest.Length; i++)
        {
            if (!rest[i].IsEmpty)
            {
                ItemSlot left = rest[i];
                groundLoot.Spawn(feet + drops[i].Offset, in left, fromProp: true);
            }
        }
    }
}
