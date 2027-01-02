// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Harvesting;
using Carbon.Maps.Data;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Props;

/// <summary>
/// One tool strike on one prop: wears the tool, damages the prop and, when it breaks, runs <see cref="PropBreaking"/>.
/// Called only under the world lock.
/// </summary>
internal sealed class PropStrikeService
{
    private readonly PropDamage _damage;
    private readonly WorldTables _tables;
    private readonly EquipmentWearService _wear;
    private readonly PropBreaking _breaking;
    private readonly IMotherlodeBlows _motherlodes;

    /// <summary>Initializes a new instance of the <see cref="PropStrikeService"/> class.</summary>
    /// <param name="damage">What a strike does to the tile.</param>
    /// <param name="tables">The tables as they are when read.</param>
    /// <param name="wear">Wears the held tool.</param>
    /// <param name="breaking">What follows when the strike breaks the prop.</param>
    /// <param name="motherlodes">What a blow on a motherlode brings instead (ADR-194 D8).</param>
    public PropStrikeService(
        PropDamage damage,
        WorldTables tables,
        EquipmentWearService wear,
        PropBreaking breaking,
        IMotherlodeBlows motherlodes)
    {
        _motherlodes = motherlodes ?? throw new ArgumentNullException(nameof(motherlodes));
        _damage = damage ?? throw new ArgumentNullException(nameof(damage));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _wear = wear ?? throw new ArgumentNullException(nameof(wear));
        _breaking = breaking ?? throw new ArgumentNullException(nameof(breaking));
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
        PropStrikeEvaluation eval = PropToolRule.Evaluate(rules, _tables.PropRegrowth.Trees, in heldSlot, in existing);

        // Only a blast brings a cracked wall down, however good the tool (ADR-228 D11); the blow costs the tool nothing.
        if (existing.Type == MapPropKind.CrackedWall)
        {
            toolWear = null;
            return new PropStrikeOutcome(false, existing, _damage.ChunkRevision(tileX, tileY), eval);
        }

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
            updated = _breaking.Broke(state, tileX, tileY, in existing, in updated);
            revision = _damage.ChunkRevision(tileX, tileY);
        }

        return new PropStrikeOutcome(true, updated, revision, eval);
    }
}
