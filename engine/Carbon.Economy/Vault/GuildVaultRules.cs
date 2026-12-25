// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;
using Carbon.Economy.Config;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Social.Guilds;

namespace Carbon.Economy.Vault;

/// <summary>
/// Pure guild vault rules (ADR-085): levels from donated gold, who may take out, and moving stacks between a bag and the vault slots. An
/// item keeps every field; freshness does not run while it is stored.
/// </summary>
public static class GuildVaultRules
{
    /// <summary>Bag or vault slot meaning "anywhere".</summary>
    public const int AnySlot = -1;

    /// <summary>Rooms of the whole vault: six rows.</summary>
    public const int MaxRooms = 6 * RoomsPerRow;

    private const int RoomsPerRow = PlayerInventoryLayout.HotbarCount;

    /// <summary>Gets the rooms a vault of <paramref name="level"/> owns: two rows at level 1 and one more per level (ADR-085 D1).</summary>
    /// <param name="level">Guild level, from 1.</param>
    /// <returns>Rooms, at most <see cref="MaxRooms"/>.</returns>
    public static int Rooms(int level) => Math.Min(MaxRooms, (level + 1) * RoomsPerRow);

    /// <summary>Gets the level that opens a room.</summary>
    /// <param name="room">Room index, from 0.</param>
    /// <returns>The lowest level whose <see cref="Rooms"/> holds it.</returns>
    public static int OpeningLevel(int room) => Math.Max(1, room / RoomsPerRow);

    /// <summary>Gets the level <paramref name="donated"/> gold reaches, never below <paramref name="floorLevel"/>.</summary>
    /// <param name="config">Guild tunables.</param>
    /// <param name="donated">Total gold given.</param>
    /// <param name="floorLevel">Level already reached (a config change never takes a level away).</param>
    /// <returns>The level and its bounds.</returns>
    public static GuildVaultProgress Progress(GuildConfig config, long donated, int floorLevel = 1)
    {
        ArgumentNullException.ThrowIfNull(config);
        GuildVaultLevelConfig[] levels = config.VaultLevels;
        long total = 0L;
        long start = 0L;
        int level = 0;
        for (int i = 0; i < levels.Length; i++)
        {
            total += levels[i].Gold;
            if (donated < total && i >= floorLevel)
            {
                break;
            }

            level = i;
            start = total;
        }

        long next = level + 1 < levels.Length ? start + levels[level + 1].Gold : 0L;
        return new GuildVaultProgress((byte)(level + 1), (byte)levels[level].Slots, start, next);
    }

    /// <summary>
    /// Gets why a member may not take anything out, or <see langword="null"/> when they may: they wait a while after
    /// joining and then take a few stacks a day. A rank that <see cref="GuildPermissions.CanWithdrawWithoutLimits"/>
    /// does neither.
    /// </summary>
    /// <param name="config">Guild tunables.</param>
    /// <param name="rank">The member's rank.</param>
    /// <param name="joinedUnixSeconds">When they joined the guild.</param>
    /// <param name="nowUnixSeconds">Now.</param>
    /// <param name="withdrawnToday">Stacks they have taken this UTC day.</param>
    public static GuildVaultResult? RefuseWithdrawal(
        GuildConfig config, GuildRank rank, long joinedUnixSeconds, long nowUnixSeconds, int withdrawnToday)
    {
        ArgumentNullException.ThrowIfNull(config);
        return GuildPermissions.CanWithdrawWithoutLimits(rank) ? null
            : nowUnixSeconds - joinedUnixSeconds < config.MemberWithdrawWaitHours * 3600L ? GuildVaultResult.JoinedTooRecently
            : withdrawnToday >= config.MemberWithdrawalsPerDay ? GuildVaultResult.DailyLimit
            : null;
    }

    /// <summary>Gets how many stacks a member may still take today; <see cref="byte.MaxValue"/> means no limit.</summary>
    /// <param name="config">Guild tunables.</param>
    /// <param name="rank">The member's rank.</param>
    /// <param name="withdrawnToday">Stacks they have taken this UTC day.</param>
    public static byte WithdrawalsLeft(GuildConfig config, GuildRank rank, int withdrawnToday)
    {
        ArgumentNullException.ThrowIfNull(config);
        return GuildPermissions.CanWithdrawWithoutLimits(rank)
            ? byte.MaxValue
            : (byte)Math.Clamp(config.MemberWithdrawalsPerDay - withdrawnToday, 0, byte.MaxValue - 1);
    }

    /// <summary>Moves up to <paramref name="quantity"/> units (0 = all) of a bag stack into the vault.</summary>
    /// <param name="bag">The bag, changed in place on success.</param>
    /// <param name="vault">Vault slots, changed in place on success.</param>
    /// <param name="capacity">Slots that accept items.</param>
    /// <param name="bagSlot">Source bag slot.</param>
    /// <param name="vaultSlot">Target vault slot or <see cref="AnySlot"/>.</param>
    /// <param name="quantity">Units to move.</param>
    /// <param name="maxStack">Largest stack of the item.</param>
    /// <returns>The stack that moved; empty when the vault has no room.</returns>
    public static ItemSlot Deposit(InventoryContainer bag, Span<ItemSlot> vault, int capacity, int bagSlot, int vaultSlot, int quantity, int maxStack)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ItemSlot source = bag.GetSlot(bagSlot);
        int wanted = quantity <= 0 || !source.IsStackable ? source.Quantity : Math.Min(quantity, source.Quantity);
        int remaining = wanted;
        capacity = Math.Min(capacity, vault.Length);
        if (vaultSlot != AnySlot)
        {
            if (vaultSlot < capacity)
            {
                remaining -= Place(ref vault[vaultSlot], in source, remaining, maxStack);
            }
        }
        else
        {
            for (int i = 0; i < capacity && remaining > 0; i++)
            {
                if (!vault[i].IsEmpty)
                {
                    remaining -= Place(ref vault[i], in source, remaining, maxStack);
                }
            }

            for (int i = 0; i < capacity && remaining > 0; i++)
            {
                if (vault[i].IsEmpty)
                {
                    remaining -= Place(ref vault[i], in source, remaining, maxStack);
                }
            }
        }

        int moved = wanted - remaining;
        if (moved <= 0)
        {
            return ItemSlot.Empty;
        }

        bag.SetSlot(bagSlot, source.Quantity > moved ? source with { Quantity = source.Quantity - moved } : ItemSlot.Empty);
        return source with { Quantity = moved };
    }

    /// <summary>Takes up to <paramref name="quantity"/> units (0 = all) out of a vault slot.</summary>
    /// <param name="vault">Vault slots, changed in place.</param>
    /// <param name="vaultSlot">Source slot, which must hold an item.</param>
    /// <param name="quantity">Units to take.</param>
    /// <returns>The stack that left the vault.</returns>
    public static ItemSlot Take(Span<ItemSlot> vault, int vaultSlot, int quantity)
    {
        ItemSlot source = vault[vaultSlot];
        int moved = quantity <= 0 || !source.IsStackable ? source.Quantity : Math.Min(quantity, source.Quantity);
        vault[vaultSlot] = source.Quantity > moved ? source with { Quantity = source.Quantity - moved } : ItemSlot.Empty;
        return source with { Quantity = moved };
    }

    /// <summary>
    /// Puts <paramref name="stack"/> into the bag, preferring <paramref name="bagSlot"/>.
    /// </summary>
    /// <param name="bag">The bag, changed in place.</param>
    /// <param name="stack">The stack to place.</param>
    /// <param name="bagSlot">Preferred slot or <see cref="AnySlot"/>.</param>
    /// <param name="maxStack">Largest stack of the item.</param>
    /// <returns>Units that did not fit.</returns>
    public static int PutInBag(InventoryContainer bag, in ItemSlot stack, int bagSlot, int maxStack)
    {
        ArgumentNullException.ThrowIfNull(bag);
        int remaining = stack.Quantity;
        if (bagSlot >= 0 && bagSlot < Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity))
        {
            ItemSlot target = bag.GetSlot(bagSlot);
            remaining -= Place(ref target, in stack, remaining, maxStack);
            bag.SetSlot(bagSlot, target);
        }

        if (remaining <= 0)
        {
            return 0;
        }

        ItemSlot rest = stack with { Quantity = remaining };
        return PlayerInventoryLayout.TryAddBagItem(bag, in rest, maxStack);
    }

    private static int Place(ref ItemSlot target, in ItemSlot source, int wanted, int maxStack)
    {
        if (target.IsEmpty)
        {
            int placed = source.IsStackable ? Math.Min(wanted, Math.Max(1, maxStack)) : wanted;
            target = source with { Quantity = placed };
            return placed;
        }

        if (target.ItemId != source.ItemId || !target.IsStackable || !source.IsStackable)
        {
            return 0;
        }

        int added = Math.Min(wanted, Math.Max(0, maxStack - target.Quantity));
        if (added > 0)
        {
            target = target.MergeWith(in source, added);
        }

        return added;
    }
}
