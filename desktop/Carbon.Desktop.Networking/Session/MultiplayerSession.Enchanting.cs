// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public bool TryEnchantItem(ushort slotIndex, EnchantAction action, ushort scrollItemId, byte lineIndex)
    {
        if (!this.IsReady ||
            _connection.Tcp is not { IsConnected: true } ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity ||
            scrollItemId == 0)
        {
            return false;
        }

        // A local pre-check only avoids pointless requests; the server re-checks everything and rolls the line (ADR-052).
        // A refusal shows only on the panel (dimmed button, red cost, shake), never as a HUD sentence.
        ushort expectedItemId;
        lock (_world.Gate)
        {
            ItemRules rules = _gameData.Items.Rules;
            ItemSlot target = _inventory.Container.GetSlot(slotIndex);
            if (target.IsEmpty)
            {
                return false;
            }

            expectedItemId = (ushort)target.ItemId;
            int tier = rules.GetItemTier(target.ItemId);
            long gold = action == EnchantAction.Enchant
                ? rules.Enchantments.GetEnchantGold(tier, target.Enchantments.AppliedCount)
                : rules.Enchantments.GetServiceGold(tier, target.Enchantments.AppliedCount);
            if (_inventory.Container.CountItem(scrollItemId) < 1 || _local.Gold < gold)
            {
                return false;
            }
        }

        ushort seq = _inventory.NextSequence();
        _forge.SendEnchant(slotIndex, expectedItemId, action, scrollItemId, lineIndex, seq);
        return true;
    }

    /// <summary>
    /// Shows a server Enchanting panel result: a new line floats its name over the player. No HUD sentences (owner UI rule),
    /// except that a request refused for coming too fast must be told apart from a game refusal.
    /// </summary>
    private void OnEnchantResultLocked(EnchantOutcomeView result, OpStatus status)
    {
        if (status == OpStatus.RateLimited)
        {
            _feedback.Notices.Add(HudNotice.Warning(GameText.Get(RequestRejections.TooFastKey)));
            return;
        }

        if (!result.Succeeded || result.Action == EnchantAction.Cleanse ||
            !_gameData.Items.Rules.Enchantments.TryGet(result.EnchantId, out EnchantDefinition def))
        {
            return;
        }

        Vector2 pos = _avatar.PositionLocked;
        _feedback.Combat.Add(new CombatFeedbackEvent(
            pos + new Vector2(0f, -16f),
            0f,
            IsCritical: result.Action == EnchantAction.Enchant,
            IsHeal: true,
            Label: string.Concat(GameText.Get(EnchantText.NameKey(def.Code)), " ", EnchantmentCatalog.RomanRank(result.Rank))));
    }
}
