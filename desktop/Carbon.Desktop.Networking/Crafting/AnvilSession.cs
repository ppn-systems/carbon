// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Crafting;
using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Networking.Crafting;

/// <summary>
/// Work on items: upgrading, enchanting and socketing at the anvil and spinning the lucky wheel. It checks only what
/// would make a request pointless, sends it, and turns the server's result into a notice.
/// </summary>
internal sealed class AnvilSession : SessionFeature, IForgeSession, ILuckyWheelSession
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly SyncedItemCatalog _items;
    private readonly SessionTransport _connection;
    private readonly InventorySession _inventory;
    private readonly SessionFeedback _feedback;

    /// <summary>Initializes the session.</summary>
    public AnvilSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        SyncedItemCatalog items,
        SessionTransport connection,
        InventorySession inventory,
        SessionFeedback feedback,
        Action<PlayerAct> began)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        this.Forge = new ForgeSession(() => _connection.Tcp, _world.Gate, this.OnForgeResultLocked, this.OnEnchantResultLocked, began);
        this.LuckyWheel = new LuckyWheelSession(() => _connection.Tcp, _world.Gate);
    }

    /// <summary>Gets the anvil's requests and last results.</summary>
    public ForgeSession Forge { get; }

    /// <summary>Gets the wheel's requests and last result.</summary>
    public LuckyWheelSession LuckyWheel { get; }

    /// <inheritdoc/>
    public float FeedbackTimer => this.Forge.FeedbackTimer;

    /// <inheritdoc/>
    public EnhancementOutcome LastOutcome => this.Forge.LastOutcome;

    /// <inheritdoc/>
    public byte LastNewLevel => this.Forge.LastNewLevel;

    /// <inheritdoc/>
    public uint ForgeResultSerial => this.Forge.ForgeResultSerial;

    /// <inheritdoc/>
    public EnchantOutcomeView LastEnchantResult
    {
        get
        {
            lock (_world.Gate)
            {
                return this.Forge.LastEnchantResultLocked;
            }
        }
    }

    /// <inheritdoc/>
    public uint EnchantResultSerial => this.Forge.EnchantResultSerial;

    /// <inheritdoc/>
    public LuckyWheelOutcomeView LastResult
    {
        get
        {
            lock (_world.Gate)
            {
                return this.LuckyWheel.LastResultLocked;
            }
        }
    }

    /// <inheritdoc/>
    public bool IsPending => this.LuckyWheel.IsPending;

    /// <inheritdoc/>
    public uint ResultSerial => this.LuckyWheel.ResultSerial;

    private bool CanSend => _avatar.IsReady && _connection.Tcp is { IsConnected: true };

    /// <inheritdoc/>
    public bool TryUpgrade(ushort slotIndex, ushort protectionItemId = 0)
    {
        if (!this.CanSend ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        // A local pre-check only avoids pointless requests; the server re-checks every cost and rolls the outcome.
        string? missing;
        lock (_world.Gate)
        {
            ItemRules rules = _items.Rules;
            ItemSlot target = _inventory.Container.GetSlot(slotIndex);
            if (!ItemEnhancementPolicy.TryGetStep(rules, in target, out EnhancementStep? step))
            {
                return false;
            }

            EnhancementStock stock = ItemEnhancementPolicy.CheckStock(_inventory.Container.Slots, step, protectionItemId);
            missing = stock == EnhancementStock.MissingMaterial ? GameText.Get("forge.missing_materials")
                : _local.Gold < step.Gold ? GameText.Get("forge.not_enough_gold")
                : stock == EnhancementStock.MissingProtection ? GameText.Get("forge.no_scroll")
                : null;

            if (missing is not null)
            {
                _feedback.Notices.Add(HudNotice.Warning(missing));
            }
        }

        if (missing is not null)
        {
            return false;
        }

        ushort seq = _inventory.NextSequence();
        this.Forge.SendUpgrade(slotIndex, protectionItemId, seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TryEnchant(ushort slotIndex, EnchantAction action, ushort scrollItemId, byte lineIndex)
    {
        if (!this.CanSend ||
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
            ItemRules rules = _items.Rules;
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
        this.Forge.SendEnchant(slotIndex, expectedItemId, action, scrollItemId, lineIndex, seq);
        return true;
    }

    /// <inheritdoc/>
    public bool TrySocket(SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex)
    {
        // The socket tab only offers actions it could check; the server re-checks everything and rolls the cut (ADR-093).
        if (!this.CanSend ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        this.Forge.SendSocket(action, slotIndex, socketIndex, gemSlotIndex, _inventory.NextSequence(), this.OnSocketRefused);
        return true;
    }

    /// <inheritdoc/>
    public bool TrySpin(ulong npcNetworkId, byte spinCount)
    {
        if (!this.CanSend ||
            npcNetworkId == 0UL ||
            this.LuckyWheel.IsPending)
        {
            return false;
        }

        lock (_world.Gate)
        {
            LuckyWheelTable table = _items.Rules.LuckyWheel;
            if (!table.IsConfigured || !table.TryGetTicketCost(spinCount, out _))
            {
                return false;
            }
        }

        ushort seq = _inventory.NextSequence();
        return this.LuckyWheel.TrySendSpin(npcNetworkId, spinCount, seq);
    }

    /// <summary>Shows a server forge result on the HUD (notification, floating label); runs under the world lock.</summary>
    private void OnForgeResultLocked(OpStatus status, EnhancementOutcome outcome, ushort itemId, byte newLevel, bool protectionConsumed)
    {
        if (status != OpStatus.Ok)
        {
            _feedback.Notices.Add(HudNotice.Warning(
                GameText.Get(status == OpStatus.RateLimited ? RequestRejections.TooFastKey
                : status == OpStatus.Conflict ? "forge.missing_costs"
                : status == OpStatus.OutOfRange ? "forge.out_of_range"
                : "forge.refused")));
            return;
        }

        if (outcome is EnhancementOutcome.Success or EnhancementOutcome.Downgrade)
        {
            _inventory.NoteForgeLocked(itemId, newLevel, rose: outcome == EnhancementOutcome.Success);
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
    private void OnEnchantResultLocked(EnchantOutcomeView result, OpStatus status)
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
            Label: string.Concat(GameText.Get(EnchantText.NameKey(def.Code)), " ", EnchantmentCatalog.RomanRank(result.Rank))));
    }

    private void OnSocketRefused(OpStatus status) =>
        _feedback.Notify(HudNotice.Warning(GameText.Get(status == OpStatus.RateLimited ? RequestRejections.TooFastKey : "forge.socket.refused")));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Forget();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Forget();

    private void Forget()
    {
        lock (_world.Gate)
        {
            this.Forge.ResetLocked();
            this.LuckyWheel.ResetLocked();
        }
    }
}
