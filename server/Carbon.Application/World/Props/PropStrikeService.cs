// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Harvesting;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Props;

/// <summary>
/// One tool strike on one prop: wears the tool, damages the prop and, when it breaks, hands out what that brings and puts
/// its yield on the ground. Called only under the world lock.
/// </summary>
internal sealed class PropStrikeService
{
    private readonly PropDamage _damage;
    private readonly WorldTables _tables;
    private readonly EquipmentWearService _wear;
    private readonly PropHarvestReward _reward;
    private readonly PropYieldOnGround _yield;
    private readonly MotherlodeStrikes _motherlodes;

    /// <summary>Initializes a new instance of the <see cref="PropStrikeService"/> class.</summary>
    /// <param name="damage">What a strike does to the tile.</param>
    /// <param name="tables">The tables as they are when read.</param>
    /// <param name="wear">Wears the held tool.</param>
    /// <param name="reward">What breaking brings the striker.</param>
    /// <param name="yield">Drops what the prop yields.</param>
    /// <param name="motherlodes">What a blow on a motherlode brings instead (ADR-194 D8).</param>
    public PropStrikeService(
        PropDamage damage,
        WorldTables tables,
        EquipmentWearService wear,
        PropHarvestReward reward,
        PropYieldOnGround yield,
        MotherlodeStrikes motherlodes)
    {
        _motherlodes = motherlodes ?? throw new ArgumentNullException(nameof(motherlodes));
        _damage = damage ?? throw new ArgumentNullException(nameof(damage));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _wear = wear ?? throw new ArgumentNullException(nameof(wear));
        _reward = reward ?? throw new ArgumentNullException(nameof(reward));
        _yield = yield ?? throw new ArgumentNullException(nameof(yield));
    }

    /// <summary>
    /// Strikes <paramref name="existing"/> at the tile with the player's active tool. <paramref name="toolWear"/> receives
    /// the worn slot, if any, for the caller to replicate.
    /// </summary>
    public PropStrikeOutcome Strike(
        PlayerState state, int tileX, int tileY, in MapProp existing, in ItemSlot heldSlot, out ItemSlot? toolWear)
    {
        ArgumentNullException.ThrowIfNull(state);
        toolWear = null;
        return state.IsCreative
            ? this.StrikeCreatively(tileX, tileY, in existing)
            : this.StrikeWithTool(state, tileX, tileY, in existing, in heldSlot, out toolWear);
    }

    private PropStrikeOutcome StrikeCreatively(int tileX, int tileY, in MapProp existing)
    {
        PropStrikeEvaluation creative = PropToolRule.Creative;
        bool damaged = _damage.TryClear(tileX, tileY, creative.Damage, creative.EffectiveTier, in existing, out MapProp updated);
        if (damaged && existing.Type == MapPropKind.Motherlode && updated.Destructibility.IsDestroyed)
        {
            _motherlodes.Cleared(tileX, tileY);
        }

        return new PropStrikeOutcome(damaged, damaged ? updated : existing, _damage.ChunkRevision(tileX, tileY), creative);
    }

    private PropStrikeOutcome StrikeWithTool(
        PlayerState state, int tileX, int tileY, in MapProp existing, in ItemSlot heldSlot, out ItemSlot? toolWear)
    {
        ItemRules rules = _tables.ItemRules;
        TreeGrowthRules trees = _tables.PropRegrowth.Trees;
        PropStrikeEvaluation eval = PropToolRule.Evaluate(rules, trees, in heldSlot, in existing);
        float harvestDmg = eval.Damage * SkillMasteryPolicy.EvaluateHarvestMultiplier(
            rules, in heldSlot, state.Progression, PropToolRule.TargetOf(existing.Category));

        toolWear = null;
        if (eval.DurabilityLoss > 0f && _wear.WearActiveTool(state, in heldSlot, eval.DurabilityLoss, out ItemSlot degradedSlot))
        {
            toolWear = degradedSlot;
        }

        if (!_damage.TryDamage(tileX, tileY, existing.Type, harvestDmg, eval.EffectiveTier, out MapProp updated))
        {
            return new PropStrikeOutcome(false, existing, _damage.ChunkRevision(tileX, tileY), eval);
        }

        uint revision = _damage.ChunkRevision(tileX, tileY);
        if (existing.Type == MapPropKind.Motherlode)
        {
            _motherlodes.Struck(state, tileX, tileY, in existing, in updated);
        }
        else if (updated.Destructibility.IsDestroyed)
        {
            BrokenProp broken = new(existing.Type, existing.GrowthStage, tileX, tileY);
            _reward.Broke(state, in broken);
            if (MapProp.IsTree(existing.Type))
            {
                updated = _damage.LeaveWhatStands(tileX, tileY, in existing, in updated);
                revision = _damage.ChunkRevision(tileX, tileY);
            }

            HarvestYield yield = _yield.Drop(state, trees, in broken);
            _reward.Earn(state, yield.Experience);
        }

        return new PropStrikeOutcome(true, updated, revision, eval);
    }
}
