// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Crafting;
using Carbon.Desktop.Networking.Player;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Crafting;

/// <summary>
/// Work on items at the anvil: upgrading (ADR-020), enchanting (ADR-052) and socketing (ADR-093). It checks only what
/// would make a request pointless, sends it, and keeps the last server result of each for the panel effects. Results
/// are recorded and turned into notices under the world lock.
/// </summary>
internal sealed class ForgeSession : SessionFeature, IForgeSession
{
    private const float FeedbackSeconds = 1.25f;

    private readonly Func<TcpSession?> _tcp;
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly SyncedItemCatalog _items;
    private readonly InventorySession _inventory;
    private readonly SessionFeedback _feedback;
    private readonly ForgeNotices _notices;
    private readonly Action<PlayerAct> _began;
    private uint _forgeResultSerial;
    private uint _enchantResultSerial;
    private EnchantOutcomeView _lastEnchantResult;

    /// <summary>Initializes the session.</summary>
    /// <param name="tcp">Gets the current TCP session, or <see langword="null"/>.</param>
    /// <param name="world">The replicated world; results are recorded under its lock.</param>
    /// <param name="avatar">The player's own character.</param>
    /// <param name="local">The player's gold.</param>
    /// <param name="items">The item rules in use.</param>
    /// <param name="inventory">The bag the items and costs are in.</param>
    /// <param name="feedback">Where notices go.</param>
    /// <param name="began">Starts the player's own act where they stand.</param>
    public ForgeSession(
        Func<TcpSession?> tcp,
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        SyncedItemCatalog items,
        InventorySession inventory,
        SessionFeedback feedback,
        Action<PlayerAct> began)
    {
        _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _began = began ?? throw new ArgumentNullException(nameof(began));
        _notices = new ForgeNotices(avatar, items, inventory, feedback);
    }

    /// <inheritdoc/>
    /// <remarks>Read without the lock, like a HUD poll.</remarks>
    public float FeedbackTimer { get; private set; }

    /// <summary>Gets a value indicating whether the last forge result was a success.</summary>
    public bool LastSucceeded { get; private set; }

    /// <inheritdoc/>
    public EnhancementOutcome LastOutcome { get; private set; }

    /// <inheritdoc/>
    public byte LastNewLevel { get; private set; }

    /// <inheritdoc/>
    public uint ForgeResultSerial => Volatile.Read(ref _forgeResultSerial);

    /// <inheritdoc/>
    public uint EnchantResultSerial => Volatile.Read(ref _enchantResultSerial);

    /// <inheritdoc/>
    public EnchantOutcomeView LastEnchantResult
    {
        get
        {
            lock (_world.Gate)
            {
                return _lastEnchantResult;
            }
        }
    }

    private bool CanSend => _avatar.IsReady && _tcp() is { IsConnected: true };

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
        this.SendUpgrade(slotIndex, protectionItemId, seq);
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
                ? rules.Enchantments.Cost.GetEnchantGold(tier, target.Enchantments.AppliedCount)
                : rules.Enchantments.Cost.GetServiceGold(tier, target.Enchantments.AppliedCount);
            if (_inventory.Container.CountItem(scrollItemId) < 1 || _local.Gold < gold)
            {
                return false;
            }
        }

        ushort seq = _inventory.NextSequence();
        this.SendEnchant(slotIndex, expectedItemId, action, scrollItemId, lineIndex, seq);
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

        this.SendSocket(action, slotIndex, socketIndex, gemSlotIndex, _inventory.NextSequence(), _notices.OnSocketRefused);
        return true;
    }

    /// <summary>Sends an upgrade request; the reply is recorded when it arrives.</summary>
    public void SendUpgrade(ushort slotIndex, ushort protectionItemId, ushort seq)
    {
        _began(PlayerAct.Hammer);
        _ = this.ExecuteUpgradeRequestAsync(slotIndex, protectionItemId, seq);
    }

    /// <summary>Sends an enchant request; the reply is recorded when it arrives.</summary>
    public void SendEnchant(ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex, ushort seq)
    {
        _began(PlayerAct.Reach);
        _ = this.ExecuteEnchantRequestAsync(slotIndex, expectedItemId, action, scrollItemId, lineIndex, seq);
    }

    /// <summary>Sends one socket action (ADR-093); <paramref name="onRefused"/> runs for a refusal, the slots arrive on their own.</summary>
    public void SendSocket(SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex, ushort seq, Action<OpStatus> onRefused)
    {
        _began(PlayerAct.Reach);
        _ = this.ExecuteSocketRequestAsync(action, slotIndex, socketIndex, gemSlotIndex, seq, onRefused);
    }

    /// <summary>Runs the pulse down; the caller holds the world lock.</summary>
    public void TickLocked(float dt)
    {
        if (this.FeedbackTimer > 0f)
        {
            this.FeedbackTimer = MathF.Max(0f, this.FeedbackTimer - dt);
        }
    }

    /// <summary>Clears the pulse on world entry or disconnect; outcome, level and serials stay. The caller holds the world lock.</summary>
    public void ResetLocked()
    {
        this.FeedbackTimer = 0f;
        this.LastSucceeded = false;
    }

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Forget();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Forget();

    private void Forget()
    {
        lock (_world.Gate)
        {
            this.ResetLocked();
        }
    }

    internal void ApplyForgeReply(OpStatus status, EnhancementOutcome outcome, ushort itemId, byte newLevel, bool protectionConsumed)
    {
        lock (_world.Gate)
        {
            if (status == OpStatus.Ok)
            {
                this.FeedbackTimer = FeedbackSeconds;
                this.LastSucceeded = outcome == EnhancementOutcome.Success;
                this.LastOutcome = outcome;
                this.LastNewLevel = newLevel;
                _ = Interlocked.Increment(ref _forgeResultSerial);
            }

            _notices.OnForgeResultLocked(status, outcome, itemId, newLevel, protectionConsumed);
        }
    }

    internal void ApplyEnchantReply(EnchantOutcomeView result, OpStatus status)
    {
        lock (_world.Gate)
        {
            _lastEnchantResult = result;
            _ = Interlocked.Increment(ref _enchantResultSerial);
            _notices.OnEnchantResultLocked(result, status);
        }
    }

    private async Task ExecuteUpgradeRequestAsync(ushort slotIndex, ushort protectionItemId, ushort seq)
    {
        TcpSession? tcp = _tcp();
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(4000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<UpgradeInventoryItem> lease = PacketFactory<UpgradeInventoryItem>.Acquire();
            lease.Value.SlotIndex = slotIndex;
            lease.Value.ProtectionItemId = protectionItemId;
            lease.Value.SequenceId = seq;

            using EnhancementResult reply = await tcp.RequestAsync<EnhancementResult>(
                lease.Value,
                reqOpts,
                predicate: null,
                CancellationToken.None).ConfigureAwait(false);
            this.ApplyForgeReply(reply.Status, reply.Outcome, reply.ItemId, reply.NewLevel, reply.ProtectionConsumed);
        }
        catch (RequestRejectedException ex)
        {
            this.ApplyForgeReply(RequestRejections.StatusOf(ex, OpStatus.Invalid), EnhancementOutcome.None, 0, 0, protectionConsumed: false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Transient transport error ignored cleanly.
        }
    }

    private async Task ExecuteEnchantRequestAsync(ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex, ushort seq)
    {
        TcpSession? tcp = _tcp();
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(4000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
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
            this.ApplyEnchantReply(new EnchantOutcomeView(
                reply.Status == OpStatus.Ok ? EnchantError.None : reply.Error == EnchantError.None ? EnchantError.InvalidRequest : reply.Error,
                reply.Action,
                reply.SlotIndex,
                reply.LineIndex,
                reply.EnchantId,
                reply.Rank), reply.Status);
        }
        catch (RequestRejectedException ex)
        {
            this.ApplyEnchantReply(
                new EnchantOutcomeView(EnchantError.InvalidRequest, action, slotIndex, lineIndex, 0, 0),
                RequestRejections.StatusOf(ex, OpStatus.Invalid));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Transient transport error ignored cleanly.
        }
    }

    private async Task ExecuteSocketRequestAsync(
        SocketAction action,
        ushort slotIndex,
        byte socketIndex,
        ushort gemSlotIndex,
        ushort seq,
        Action<OpStatus> onRefused)
    {
        TcpSession? tcp = _tcp();
        if (tcp is null || !tcp.IsConnected)
        {
            return;
        }

        try
        {
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(4000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<SocketItemRequest> lease = PacketFactory<SocketItemRequest>.Acquire();
            SocketItemRequest request = lease.Value;
            request.Action = action;
            request.SlotIndex = slotIndex;
            request.SocketIndex = socketIndex;
            request.GemSlotIndex = gemSlotIndex;
            request.SequenceId = seq;

            using MutationResult reply = await tcp.RequestAsync<MutationResult>(
                request,
                reqOpts,
                MutationReplies.SocketItem,
                CancellationToken.None).ConfigureAwait(false);
            if (reply.Status != OpStatus.Ok)
            {
                onRefused(reply.Status);
            }
        }
        catch (RequestRejectedException ex)
        {
            onRefused(RequestRejections.StatusOf(ex, OpStatus.Invalid));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Transient transport error ignored cleanly.
        }
    }
}
