// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public bool TryEnchantItem(ushort slotIndex, EnchantAction action, ushort scrollItemId, byte lineIndex)
    {
        if (!this.IsReady ||
            _tcpSession is not { IsConnected: true } ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity ||
            scrollItemId == 0)
        {
            return false;
        }

        // A local pre-check only avoids pointless requests; the server re-checks everything and rolls the line (ADR-052).
        string? missing = null;
        ushort expectedItemId;
        lock (_worldGate)
        {
            ItemRules rules = _items.Rules;
            ItemSlot target = _inventory.GetSlot(slotIndex);
            if (target.IsEmpty)
            {
                return false;
            }

            expectedItemId = (ushort)target.ItemId;
            int tier = rules.GetItemTier(target.ItemId);
            long gold = action == EnchantAction.Enchant
                ? rules.Enchantments.GetEnchantGold(tier, target.Enchantments.AppliedCount)
                : rules.Enchantments.GetServiceGold(tier);
            if (_inventory.CountItem(scrollItemId) < 1)
            {
                missing = GameText.Get("enchanting.error.missing_scroll");
            }
            else if (_local.Gold < gold)
            {
                missing = GameText.Get("enchanting.error.not_enough_gold");
            }

            if (missing is not null)
            {
                _hudNotifications.Add(missing);
            }
        }

        if (missing is not null)
        {
            return false;
        }

        ushort seq = ++_itemSeqId;
        _ = this.ExecuteEnchantRequestAsync(slotIndex, expectedItemId, action, scrollItemId, lineIndex, seq);
        return true;
    }

    private async Task ExecuteEnchantRequestAsync(ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex, ushort seq)
    {
        TcpSession? tcp = _tcpSession;
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(4000).WithEncrypt(tcp.State.EncryptionEnabled);
            using PacketScope<EnchantItemRequest> lease = PacketFactory<EnchantItemRequest>.Acquire();
            EnchantItemRequest request = lease.Value;
            request.SlotIndex = slotIndex;
            request.ExpectedItemId = expectedItemId;
            request.Action = action;
            request.ScrollItemId = scrollItemId;
            request.LineIndex = lineIndex;
            request.SequenceId = seq;

            using EnchantItemResult reply = await tcp.RequestAsync<EnchantItemResult>(
                request,
                reqOpts,
                predicate: null,
                CancellationToken.None).ConfigureAwait(false);
            this.ApplyEnchantResult(new EnchantResultView(
                reply.Status == OpStatus.Ok ? EnchantError.None : reply.Error == EnchantError.None ? EnchantError.InvalidRequest : reply.Error,
                reply.Action,
                reply.SlotIndex,
                reply.LineIndex,
                reply.EnchantId,
                reply.Rank));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Transient transport error ignored cleanly.
        }
    }

    /// <summary>Records a server Enchanting panel result for the HUD (result effect, notification, floating label).</summary>
    private void ApplyEnchantResult(EnchantResultView result)
    {
        lock (_worldGate)
        {
            _lastEnchantResult = result;
            _ = Interlocked.Increment(ref _enchantResultSerial);
            if (!result.Succeeded)
            {
                _hudNotifications.Add(GameText.Get(EnchantText.ErrorKey(result.Error)));
                return;
            }

            ItemRules rules = _items.Rules;
            ItemSlot item = result.SlotIndex < _inventory.Capacity ? _inventory.GetSlot(result.SlotIndex) : ItemSlot.Empty;
            string itemName = _items.GetDisplayName(item.ItemId);
            string enchantName = rules.Enchantments.TryGet(result.EnchantId, out EnchantDefinition def)
                ? GameText.Get(EnchantText.NameKey(def.Code))
                : string.Empty;
            TextArg itemArg = new("item", itemName);
            TextArg enchantArg = new("enchant", enchantName);
            TextArg rankArg = new("rank", EnchantmentCatalog.RomanRank(result.Rank));
            string note = result.Action switch
            {
                EnchantAction.Enchant => GameText.Format("enchanting.note.added", itemArg, enchantArg, rankArg),
                EnchantAction.Cleanse => GameText.Format("enchanting.note.cleansed", itemArg, enchantArg),
                EnchantAction.Reroll => GameText.Format("enchanting.note.rerolled", itemArg, enchantArg, rankArg),
                _ => string.Empty,
            };
            if (note.Length == 0)
            {
                return;
            }

            _hudNotifications.Add(note);
            Vector2 pos = _simulation is not null && _simulation.Entities.IsAlive(_localPlayer)
                ? _simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                : Vector2.Zero;
            _combatEvents.Add(new CombatFeedbackEvent(
                pos + new Vector2(0f, -16f),
                0f,
                IsCritical: result.Action == EnchantAction.Enchant,
                IsHeal: true,
                Label: result.Action == EnchantAction.Cleanse ? GameText.Get("enchanting.label.cleansed") : $"{enchantName} {EnchantmentCatalog.RomanRank(result.Rank)}"));
        }
    }
}
