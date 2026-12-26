// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The local player's bag and hotbar as the server last told it: the slots, the selected slot, the copy the HUD reads
/// without a lock, the seconds perishables have aged since, and whether the whole bag has arrived. Every change ages,
/// writes and publishes in one step.
/// </summary>
/// <param name="world">The replicated world; the slots are written under its lock.</param>
internal sealed class InventoryBag(ReplicatedWorld world)
{
    private const float MinLocalFreshnessSeconds = 0.01f;

    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private float _unpublishedSeconds;
    private volatile ItemSlot[] _published = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

    /// <summary>Gets the lock the slots are written under: the world's.</summary>
    public Lock Gate => _world.Gate;

    /// <summary>Gets the slots, written under <see cref="Gate"/>.</summary>
    public InventoryContainer Container { get; } = new(PlayerInventoryLayout.TotalCapacity);

    /// <summary>Gets or sets the selected hotbar slot.</summary>
    public byte SelectedSlot { get; set; }

    /// <summary>Gets whether the server's whole bag has been read, so a later change is news.</summary>
    public bool HasArrived { get; private set; }

    /// <summary>Takes what a slot holds now.</summary>
    /// <param name="slotIndex">The slot; one past the bag changes nothing.</param>
    /// <param name="next">What it holds.</param>
    /// <returns>Whether the slot's item, forge level or quantity changed; wear and freshness alone do not count.</returns>
    public bool PutLocked(int slotIndex, in ItemSlot next)
    {
        this.FoldCountdownLocked();
        bool changed = false;
        if ((uint)slotIndex < (uint)this.Container.Capacity)
        {
            ItemSlot previous = this.Container.GetSlot(slotIndex);
            this.Container.SetSlot(slotIndex, in next);
            changed = previous.ItemId != next.ItemId || previous.Quantity != next.Quantity || previous.UpgradeLevel != next.UpgradeLevel;
        }

        this.PublishLocked();
        return changed;
    }

    /// <summary>Takes the server's whole bag, which has now arrived.</summary>
    public void ReplaceLocked(InventoryContainer whole)
    {
        ArgumentNullException.ThrowIfNull(whole);
        this.FoldCountdownLocked();
        for (int i = 0; i < this.Container.Capacity; i++)
        {
            ItemSlot slot = whole.GetSlot(i);
            this.Container.SetSlot(i, in slot);
        }

        this.PublishLocked();
        this.HasArrived = true;
    }

    /// <summary>Takes that the whole bag is being asked for again; the slots stay as they are.</summary>
    public void ExpectLocked() => this.HasArrived = false;

    /// <summary>Empties the bag.</summary>
    public void ForgetLocked()
    {
        this.Container.Clear();
        this.PublishLocked();
        this.HasArrived = false;
    }

    /// <summary>
    /// Counts perishable stacks down locally between server updates (ADR-016). Only the seconds are counted: the reads
    /// take them off, so a frame writes and copies nothing. The server stays authoritative and sends the spoiled
    /// replacement; the local countdown never reaches zero (zero means not perishable).
    /// </summary>
    public void AgeLocked(float dt) => _unpublishedSeconds += dt;

    /// <summary>Gets the published copy of one slot; empty past the bag. Needs no lock.</summary>
    public ItemSlot GetSlot(int slotIndex)
    {
        ItemSlot[] slots = _published;
        return (uint)slotIndex < (uint)slots.Length ? Aged(slots[slotIndex], _unpublishedSeconds) : ItemSlot.Empty;
    }

    /// <summary>Copies the slots as they are now.</summary>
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

    private static ItemSlot Aged(in ItemSlot slot, float seconds) =>
        slot.IsPerishable ? slot with { FreshnessSeconds = MathF.Max(MinLocalFreshnessSeconds, slot.FreshnessSeconds - seconds) } : slot;

    // Hands the HUD a copy of the slots as they are now.
    private void PublishLocked()
    {
        this.FoldCountdownLocked();
        ItemSlot[] snapshot = new ItemSlot[this.Container.Capacity];
        this.Container.Slots.CopyTo(snapshot);
        _published = snapshot;
    }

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
}
