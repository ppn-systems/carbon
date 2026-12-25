// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Items.Harvesting;

/// <summary>How a swing fares against a prop: what the tool is judged against, and what it does (ADR-040 D1).</summary>
public static class PropToolRule
{
    /// <summary>A strike in Creative Mode: whatever can be broken breaks at once, with no wear.</summary>
    public static PropStrikeEvaluation Creative { get; } = new(999999f, byte.MaxValue, 0f, ToolStrikeOutcome.Optimal);

    /// <summary>Gets what a tool is judged against on a prop of <paramref name="category"/>.</summary>
    public static ToolTargetKind TargetOf(PropCategory category) =>
        category == PropCategory.Mineral ? ToolTargetKind.Mineral : ToolTargetKind.Flora;

    /// <summary>Evaluates the held item against <paramref name="prop"/>: a tree stump is dug, everything else struck.</summary>
    public static PropStrikeEvaluation Evaluate(ItemRules rules, TreeGrowthRules trees, in ItemSlot held, in MapProp prop)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(trees);
        return MapProp.IsTree(prop.Type) && prop.GrowthStage == TreeGrowthStage.Stump
            ? ToolUsagePolicy.EvaluateStumpDig(rules, in held, trees.DigBareHandDamage, trees.DigAxeEfficiency)
            : ToolUsagePolicy.EvaluatePropStrike(rules, in held, TargetOf(prop.Category), prop.Destructibility.HarvestTier);
    }
}
