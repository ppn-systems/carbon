// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.Sockets;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The local player's bag and hotbar: the server's slots, the published copy the HUD reads, the selected slot, and the
/// requests that move, drop, split, sort, destroy and craft items. The server decides every one of them.
/// </summary>
internal sealed class InventorySession
{
    private const float MinLocalFreshnessSeconds = 0.01f;
    private const int SnapshotTimeoutMs = 5000;
    private const int SnapshotRetryMs = 2000;

    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly SyncedItemCatalog _items;
    private readonly SessionTransport _connection;
    private readonly GameplayCommandSender _commands;
    private readonly SessionFeedback _feedback;
    private readonly SyncedFoodCatalog _foods;
    private readonly InventoryGainTracker _gains = new();
    private bool _loaded;
    private IncomingBag? _incoming;
    private float _unpublishedSeconds;
    private volatile ItemSlot[] _published = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private ushort _itemSeqId;

    /// <summary>Initializes an empty bag.</summary>
    public InventorySession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        SyncedItemCatalog items,
        SessionTransport connection,
        GameplayCommandSender commands,
        SessionFeedback feedback,
        SyncedFoodCatalog foods)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _foods = foods ?? throw new ArgumentNullException(nameof(foods));
    }

    /// <summary>Gets the slots, written under the world lock.</summary>
    public InventoryContainer Container { get; } = new(PlayerInventoryLayout.TotalCapacity);

    /// <summary>Gets or sets the selected hotbar slot.</summary>
    public byte SelectedSlot { get; set; }

    /// <summary>Gets or sets whether the server's snapshot has been read, so a later change is news.</summary>
    public bool Loaded
    {
        get => _loaded;
        set
        {
            _loaded = value;
            _gains.Rebase(this.Container); // what is in the bag at either edge of a sync is not news
        }
    }

    private bool CanSend => _avatar.IsReady && _connection.Tcp is { IsConnected: true };

    /// <summary>Gets the sequence id of the next item request.</summary>
    public ushort NextSequence() => ++_itemSeqId;

    /// <summary>Empties the bag.</summary>
    public void ResetLocked()
    {
        this.Container.Clear();
        this.PublishLocked();
        this.Loaded = false;
        _incoming = null;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public void SelectHotbarSlot(byte slotIndex)
    {
        if (slotIndex >= 9)
        {
            return;
        }

        this.SelectedSlot = slotIndex;
        if (_connection.IsConnected)
        {
            _ = _commands.SendHotbarSlotAsync(slotIndex);
        }
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryMoveInventorySlot(ushort fromSlot, ushort toSlot)
    {
        if (!this.CanSend ||
            fromSlot >= PlayerInventoryLayout.TotalCapacity ||
            toSlot >= PlayerInventoryLayout.TotalCapacity ||
            fromSlot == toSlot)
        {
            return false;
        }

        ushort expectedItemId;
        lock (_world.Gate)
        {
            ItemSlot src = this.Container.GetSlot(fromSlot);
            ItemSlot dst = this.Container.GetSlot(toSlot);
            if (src.IsEmpty ||
                !PlayerInventoryLayout.CanAcceptSlotItem(_items.Rules, toSlot, in src) ||
                !PlayerInventoryLayout.CanAcceptSlotItem(_items.Rules, fromSlot, in dst))
            {
                return false;
            }

            expectedItemId = (ushort)src.ItemId;
        }

        ushort seq = this.NextSequence();
        _ = _commands.SendMoveInventorySlotAsync(fromSlot, toSlot, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryQuickMoveInventorySlot(ushort slotIndex)
    {
        if (!this.CanSend ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        int dest;
        lock (_world.Gate)
        {
            ItemSlot source = this.Container.GetSlot(slotIndex);
            if (source.IsEmpty)
            {
                return false;
            }

            dest = ResolveQuickMoveTargetSlot(this.Container, _items, slotIndex, in source);
        }

        return dest >= 0 && this.TryMoveInventorySlot(slotIndex, (ushort)dest);
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryDropInventoryItem(ushort slotIndex, int quantity)
    {
        if (!this.CanSend ||
            slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        ushort expectedItemId;
        lock (_world.Gate)
        {
            ItemSlot slot = this.Container.GetSlot(slotIndex);
            if (slot.IsEmpty)
            {
                return false;
            }

            expectedItemId = (ushort)slot.ItemId;
        }

        ushort seq = this.NextSequence();
        _ = _commands.SendDropInventoryItemAsync(slotIndex, quantity, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TrySplitInventorySlot(ushort fromSlot, int quantity)
    {
        if (!this.CanSend || fromSlot >= PlayerInventoryLayout.BagLimit)
        {
            return false;
        }

        ushort expectedItemId;
        int target;
        lock (_world.Gate)
        {
            ItemSlot source = this.Container.GetSlot(fromSlot);
            if (source.IsEmpty || !source.IsStackable || quantity <= 0 || quantity >= source.Quantity)
            {
                return false;
            }

            Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            this.Container.Slots.CopyTo(slots);
            target = InventoryActionPolicy.FindSplitTargetSlot(slots, fromSlot);
            expectedItemId = (ushort)source.ItemId;
            if (target < 0)
            {
                _feedback.Notices.Add(HudNotice.Warning(GameText.Get("inventory.split.no_space")));
                return false;
            }
        }

        ushort seq = this.NextSequence();
        _ = _commands.SendSplitInventorySlotAsync(fromSlot, (ushort)target, (ushort)quantity, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TrySortInventory()
    {
        if (!this.CanSend)
        {
            return false;
        }

        ushort seq = this.NextSequence();
        _ = _commands.SendSortInventoryAsync(seq);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryDestroyInventoryItem(ushort slotIndex, int quantity)
    {
        if (!this.CanSend || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        ushort expectedItemId;
        lock (_world.Gate)
        {
            ItemSlot slot = this.Container.GetSlot(slotIndex);
            if (slot.IsEmpty)
            {
                return false;
            }

            expectedItemId = (ushort)slot.ItemId;
        }

        ushort seq = this.NextSequence();
        _ = _commands.SendDestroyInventoryItemAsync(slotIndex, quantity, expectedItemId, seq);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryCreativeSpawnItem(
        ushort itemId,
        ushort quantity,
        ushort targetSlot,
        Carbon.Contracts.Items.CreativeInventoryOp operation)
    {
        if (!this.CanSend)
        {
            return false;
        }

        if ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) == 0)
        {
            return false;
        }

        _ = _commands.SendCreativeSpawnItemAsync(itemId, quantity, targetSlot, operation);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryCraftRecipe(ushort recipeId, ushort quantity = 1)
    {
        if (!this.CanSend ||
            quantity == 0 ||
            quantity > CraftingLimits.MaxPerRequest ||
            !_items.Rules.Recipes.TryGet(recipeId, out CraftingRecipe? recipe))
        {
            return false;
        }

        lock (_world.Gate)
        {
            int bagCap = Math.Min(PlayerInventoryLayout.BagLimit, this.Container.Capacity);
            for (int rIdx = 0; rIdx < recipe.Ingredients.Count; rIdx++)
            {
                RecipeIngredient ing = recipe.Ingredients[rIdx];
                int needed = ing.Quantity * quantity;
                int avail = 0;
                for (int s = 0; s < bagCap; s++)
                {
                    ItemSlot cur = this.Container.GetSlot(s);
                    if (cur.ItemId == ing.ItemId && cur.Quantity > 0 && cur.UpgradeLevel == 0)
                    {
                        avail += cur.Quantity;
                    }
                }

                if (avail < needed)
                {
                    return false;
                }
            }
        }

        _ = _commands.SendCraftItemAsync(recipeId, quantity);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public ItemSlot GetSlot(int slotIndex)
    {
        ItemSlot[] slots = _published;
        return (uint)slotIndex < (uint)slots.Length ? Aged(slots[slotIndex], _unpublishedSeconds) : ItemSlot.Empty;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public void CopySlots(Span<ItemSlot> destination)
    {
        lock (_world.Gate)
        {
            ReadOnlySpan<ItemSlot> source = this.Container.Slots;
            int count = Math.Min(destination.Length, source.Length);
            for (int i = 0; i < count; i++)
            {
                destination[i] = Aged(source[i], _unpublishedSeconds);
            }
        }
    }

    /// <summary>Hands the HUD a copy of the slots as they are now; the caller holds the world lock.</summary>
    public void PublishLocked()
    {
        this.FoldCountdownLocked();
        ItemSlot[] snapshot = new ItemSlot[this.Container.Capacity];
        this.Container.Slots.CopyTo(snapshot);
        _published = snapshot;
    }

    /// <summary>
    /// Counts perishable stacks down locally between server updates (ADR-016). Only the seconds are counted: the reads
    /// take them off, so a frame writes and copies nothing. The server stays authoritative and sends the spoiled
    /// replacement; the local countdown never reaches zero (zero means not perishable).
    /// </summary>
    public void AgePerishableSlotsLocked(float dt) => _unpublishedSeconds += dt;

    private static ItemSlot Aged(in ItemSlot slot, float seconds) =>
        slot.IsPerishable ? slot with { FreshnessSeconds = MathF.Max(MinLocalFreshnessSeconds, slot.FreshnessSeconds - seconds) } : slot;

    // Before a slot is written: the counted seconds belong to the stacks that were there while they passed.
    private void FoldCountdownLocked()
    {
        if (_unpublishedSeconds <= 0f)
        {
            return;
        }

        for (int i = 0; i < this.Container.Capacity; i++)
        {
            ItemSlot slot = this.Container.GetSlot(i);
            if (slot.IsPerishable)
            {
                this.Container.SetSlot(i, Aged(in slot, _unpublishedSeconds));
            }
        }

        _unpublishedSeconds = 0f;
    }

    /// <summary>
    /// Reads the server's whole bag into a new container and, only once the list is complete, puts it on screen. Until
    /// then the bag on screen stays as it was, and pushed changes go into both.
    /// </summary>
    /// <exception cref="TimeoutException">The server stayed silent too long.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="ct"/> ran out before the list was complete.</exception>
    public async Task FetchSnapshotAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct)
    {
        IncomingBag incoming = new(this.Container.Capacity);
        lock (_world.Gate)
        {
            this.Loaded = false;
            _incoming = incoming;
        }

        using PacketScope<InventoryRequest> lease = PacketFactory<InventoryRequest>.Acquire();
        await foreach (InventorySlotItem item in tcp.StreamAnsweredAsync<InventorySlotItem>(
            lease.Value,
            reqOpts,
            ct).ConfigureAwait(false))
        {
            if (item.IsTerminator || item.SlotIndex >= this.Container.Capacity)
            {
                continue;
            }

            ItemSlot rawSlot = new(
                item.ItemId,
                item.Count,
                0UL,
                item.Durability,
                FreshnessSeconds: item.FreshnessSeconds,
                Enchantments: new ItemEnchantments(item.EnchantLines, item.EnchantCount),
                Sockets: new ItemSockets(item.Sockets));
            ItemSlot hydrated = ItemEnhancementPolicy.WithUpgradeLevel(in rawSlot, item.UpgradeLevel);
            lock (_world.Gate)
            {
                incoming.Take(item.SlotIndex, in hydrated);
            }
        }

        lock (_world.Gate)
        {
            // Emptied or asked for again meanwhile: this list is no longer the bag.
            if (!ReferenceEquals(_incoming, incoming))
            {
                return;
            }

            _incoming = null;
            this.FoldCountdownLocked();
            for (int i = 0; i < this.Container.Capacity; i++)
            {
                ItemSlot slot = incoming.Items.GetSlot(i);
                this.Container.SetSlot(i, in slot);
            }

            this.PublishLocked();
            this.Loaded = true;
        }
    }

    /// <summary>
    /// Asks for the bag until it is complete, one limited request at a time, for as long as <paramref name="tcp"/> is the
    /// session's connection.
    /// </summary>
    public async Task RefillAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && tcp.IsConnected && ReferenceEquals(_connection.Tcp, tcp))
        {
            try
            {
                using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limit.CancelAfter(SnapshotTimeoutMs);
                await this.FetchSnapshotAsync(tcp, reqOpts, limit.Token).ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Refused, unanswered or cut off: the old bag stays on screen and the next request replaces it.
            }

            try
            {
                await Task.Delay(SnapshotRetryMs, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    public void OnSlotChanged(InventorySlotChanged pkt)
    {
        lock (_world.Gate)
        {
            this.FoldCountdownLocked();
            _incoming?.Push(pkt);
            if (InventorySlotApplier.Apply(pkt, this.Container) && this.Loaded)
            {
                _gains.Touch();
            }

            this.PublishLocked();
        }
    }

    /// <summary>Takes a forge reply that moved an item's level; the caller holds the world lock.</summary>
    public void NoteForgeLocked(uint itemId, byte newLevel, bool rose) => _gains.NoteForge(itemId, newLevel, rose);

    /// <summary>Announces what was gained once the pushes have settled.</summary>
    public void AnnounceGainsLocked(float dt)
    {
        if (_gains.Pending)
        {
            _gains.Step(dt, this.Container, _items, _foods, _avatar.PositionLocked, _feedback.Combat, _feedback.Notices);
        }
    }

    // ADR-035: an item about to break, or broken and destroyed. The slot itself arrives in OnSlotChanged.
    public void OnDurabilityAlert(ItemDurabilityAlert pkt)
    {
        lock (_world.Gate)
        {
            Vector2 localPos = _avatar.PositionLocked;
            DurabilityAlertFeedback.Apply(
                pkt.Kind,
                pkt.ItemId,
                pkt.UpgradeLevel,
                _items.GetDisplayName(pkt.ItemId),
                localPos,
                _feedback.Notices,
                _feedback.Combat,
                _feedback.ItemBreaks);
        }
    }

    /// <summary>Gets where a quick move takes <paramref name="source"/> from <paramref name="slotIndex"/>; <c>-1</c> for nowhere.</summary>
    internal static int ResolveQuickMoveTargetSlot(InventoryContainer container, SyncedItemCatalog items, ushort slotIndex, in ItemSlot source)
    {
        if (slotIndex < PlayerInventoryLayout.BagLimit &&
            items.Rules.Items.TryGet(source.ItemId, out ItemArchetype? def))
        {
            int equipSlot = PlayerInventoryLayout.GetQuickEquipSlotIndex(container.Slots, def.EquipSlot);
            if (equipSlot >= 0)
            {
                return equipSlot;
            }
        }

        if (slotIndex >= PlayerInventoryLayout.BagLimit)
        {
            int bagSlot = FindOpenOrMergeSlot(container, items, in source, PlayerInventoryLayout.BackpackStart, Math.Min(PlayerInventoryLayout.BagLimit, container.Capacity));
            if (bagSlot < 0)
            {
                bagSlot = FindOpenOrMergeSlot(container, items, in source, 0, Math.Min(PlayerInventoryLayout.HotbarCount, container.Capacity));
            }

            return bagSlot;
        }

        int start = slotIndex < PlayerInventoryLayout.HotbarCount ? PlayerInventoryLayout.BackpackStart : 0;
        int end = slotIndex < PlayerInventoryLayout.HotbarCount
            ? Math.Min(PlayerInventoryLayout.BagLimit, container.Capacity)
            : Math.Min(PlayerInventoryLayout.HotbarCount, container.Capacity);
        return FindOpenOrMergeSlot(container, items, in source, start, end);
    }

    private static int FindOpenOrMergeSlot(InventoryContainer container, SyncedItemCatalog items, in ItemSlot source, int startInclusive, int endExclusive)
    {
        if (source.IsStackable)
        {
            int maxStack = items.GetMaxStackSize(source.ItemId);
            for (int i = startInclusive; i < endExclusive; i++)
            {
                ItemSlot candidate = container.GetSlot(i);
                if (candidate.ItemId == source.ItemId && candidate.IsStackable && candidate.Quantity < maxStack)
                {
                    return i;
                }
            }
        }

        for (int i = startInclusive; i < endExclusive; i++)
        {
            if (container.GetSlot(i).IsEmpty)
            {
                return i;
            }
        }

        return -1;
    }

    public bool HasRespecElixirLocked()
    {
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, this.Container.Capacity);
        for (int i = 0; i < bagLimit; i++)
        {
            ItemSlot slot = this.Container.GetSlot(i);
            if (!slot.IsEmpty &&
                slot.Quantity > 0 &&
                _items.Rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) &&
                def is { ResetsAttributes: true })
            {
                return true;
            }
        }

        return false;
    }

    // The bag being read. A slot pushed during the read is newer than, or about to be pushed again after, the list's line.
    private sealed class IncomingBag(int capacity)
    {
        private readonly bool[] _pushed = new bool[capacity];

        public InventoryContainer Items { get; } = new(capacity);

        public void Take(int slotIndex, in ItemSlot slot)
        {
            if (!_pushed[slotIndex])
            {
                this.Items.SetSlot(slotIndex, in slot);
            }
        }

        public void Push(InventorySlotChanged pkt)
        {
            if (pkt.SlotIndex < _pushed.Length)
            {
                _pushed[pkt.SlotIndex] = true;
                _ = InventorySlotApplier.Apply(pkt, this.Items);
            }
        }
    }
}
