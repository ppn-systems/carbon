// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Economy.Enchanting;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Networking.Economy.Crafting;

/// <summary>What the player is told about the anvil's replies: the notice and the label that floats over them.</summary>
internal sealed class ForgeNotices(LocalAvatar avatar, SyncedItemCatalog items, InventoryGainTracker news, SessionFeedback feedback)
{
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly InventoryGainTracker _news = news ?? throw new ArgumentNullException(nameof(news));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));

    /// <summary>Says why the anvil did no work: an upgrade or a drill (ADR-197); runs under the world lock.</summary>
    public void OnRefusedLocked(OpStatus status) => _feedback.Notices.Add(HudNotice.Warning(
        GameText.Get(status == OpStatus.RateLimited ? RequestRejections.TooFastKey
        : status == OpStatus.Conflict ? "forge.missing_costs"
        : status == OpStatus.OutOfRange ? "forge.out_of_range"
        : "forge.refused")));

    /// <summary>Shows a server forge result on the HUD (notification, floating label); runs under the world lock.</summary>
    public void OnForgeResultLocked(OpStatus status, ForgeSeriesView series)
    {
        ArgumentNullException.ThrowIfNull(series);
        if (status != OpStatus.Ok)
        {
            this.OnRefusedLocked(status);
            return;
        }

        // A series is told once, as what it did to the item as a whole.
        EnhancementOutcome outcome = series.Net;
        ushort itemId = series.ItemId;
        byte newLevel = series.NewLevel;
        bool protectionConsumed = series.ProtectionConsumed;
        if (outcome != EnhancementOutcome.Destroyed)
        {
            _news.NoteForgeLocked(itemId, series.PreviousLevel, newLevel);
        }

        string name = _items.GetDisplayName(itemId);
        (string note, string label) = outcome switch
        {
            EnhancementOutcome.Success => ("forge.note.success", "forge.label.success"),
            EnhancementOutcome.NoChange => (protectionConsumed ? "forge.note.no_change_guarded" : "forge.note.no_change", "forge.label.no_change"),
            EnhancementOutcome.Downgrade => ("forge.note.downgrade", "forge.label.downgrade"),
            EnhancementOutcome.Destroyed => ("forge.note.destroyed", "forge.label.destroyed"),
            EnhancementOutcome.None => (string.Empty, string.Empty),
            _ => (string.Empty, string.Empty),
        };

        if (note.Length == 0)
        {
            return;
        }

        TextArg itemArg = new("item", name);
        TextArg levelArg = new("level", newLevel);
        NoticeTone noteTone = outcome switch
        {
            EnhancementOutcome.Success => NoticeTone.Success,
            EnhancementOutcome.Downgrade => NoticeTone.Warning,
            EnhancementOutcome.Destroyed => NoticeTone.Error,
            EnhancementOutcome.NoChange or EnhancementOutcome.None => NoticeTone.Info,
            _ => NoticeTone.Info,
        };
        _feedback.Notices.Add(new HudNotice(GameText.Format(note, itemArg, levelArg), noteTone));
        Vector2 pos = _avatar.PositionLocked;
        _feedback.Combat.Add(new CombatFeedbackEvent(
            pos + new Vector2(0f, -16f),
            0f,
            IsCritical: outcome != EnhancementOutcome.NoChange,
            IsHeal: outcome == EnhancementOutcome.Success,
            Label: GameText.Format(label, levelArg)));
    }

    /// <summary>
    /// Shows a server Enchanting panel result: a new line floats its name over the player. No HUD sentences (owner UI rule),
    /// except that a request refused for coming too fast must be told apart from a game refusal.
    /// </summary>
    public void OnEnchantResultLocked(EnchantOutcomeView result, OpStatus status)
    {
        if (status == OpStatus.RateLimited)
        {
            _feedback.Notices.Add(HudNotice.Warning(GameText.Get(RequestRejections.TooFastKey)));
            return;
        }

        if (!result.Succeeded || result.Action == EnchantAction.Cleanse ||
            !_items.Rules.Enchantments.TryGet(result.EnchantId, out EnchantDefinition def))
        {
            return;
        }

        Vector2 pos = _avatar.PositionLocked;
        _feedback.Combat.Add(new CombatFeedbackEvent(
            pos + new Vector2(0f, -16f),
            0f,
            IsCritical: result.Action == EnchantAction.Enchant,
            IsHeal: true,
            Label: string.Concat(GameText.Get(EnchantText.NameKey(def.Code)), " ", EnchantText.RomanRank(result.Rank))));
    }

    /// <summary>Says why a socket action was refused.</summary>
    public void OnSocketRefused(OpStatus status) =>
        _feedback.Notify(HudNotice.Warning(GameText.Get(status == OpStatus.RateLimited ? RequestRejections.TooFastKey : "forge.socket.refused")));
}
