// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Harvesting;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// What the hero is told about their own blow: a tool too weak, a sword on wood, a house that is not theirs. Runs under
/// the world lock.
/// </summary>
/// <param name="bag">The held tool decides the warning.</param>
/// <param name="items">The item rules in use.</param>
/// <param name="feedback">Where warnings go.</param>
internal sealed class HeroBlowNotices(InventoryBag bag, SyncedItemCatalog items, SessionFeedback feedback)
{
    private readonly InventoryBag _bag = bag ?? throw new ArgumentNullException(nameof(bag));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    private readonly RefusedBlowNotice _refused = new();

    /// <summary>Takes a blow that reached a prop the hero was near enough to strike.</summary>
    public void OnPropStruckLocked(in PropImpactEvent impact)
    {
        if (!impact.WasTierBlocked && impact.DamageDealt <= 0.5f)
        {
            return;
        }

        ItemSlot held = _bag.Container.GetSlot(_bag.SelectedSlot);
        PropStrikeEvaluation eval = ToolUsagePolicy.EvaluatePropStrike(
            _items.Rules, in held, PropToolRule.TargetOf(impact.Category), impact.HarvestTier);
        if (impact.WasTierBlocked)
        {
            string warn = eval.Outcome != ToolStrikeOutcome.Optimal
                ? ToolWarningText.Describe(eval.Outcome, impact.HarvestTier)
                : ToolWarningText.Describe(ToolStrikeOutcome.InsufficientTier, impact.HarvestTier);
            _feedback.Combat.Add(new CombatFeedbackEvent(impact.WorldPosition, 0f, IsCritical: false, IsHeal: false, Label: warn));
            _feedback.Notices.Add(HudNotice.Warning(warn));
        }
        else if (eval.Outcome == ToolStrikeOutcome.SwordMisuseOnWood)
        {
            _feedback.Notices.Add(HudNotice.Warning(ToolWarningText.Describe(eval.Outcome, impact.HarvestTier)));
        }
    }

    /// <summary>Takes a structure that resisted the hero's swing (ADR-136 D2).</summary>
    public void OnPieceResistedLocked(double nowSeconds)
    {
        if (_refused.TryTake(nowSeconds, out HudNotice notice))
        {
            _feedback.Notices.Add(notice);
        }
    }
}
