// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Application.World;
using Carbon.Items.Catalog;
using Carbon.Application.World.Players;
using Carbon.Economy.Loot;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// Everything a handover can move, added up: bags and purses (live for who is in a world, saved for who is not), the
/// ground, listings, claim boxes, letters, the guild vault with its donations, and the fees, tax and postage the script
/// knows it paid. No step may change the sum.
/// </summary>
internal sealed class GoodsCount(TestDatabase database, PersistenceStores stores, TimeProvider time)
{
    private const int Every = 1_000;

    private readonly Dictionary<Guid, (string Name, ulong Connection)> _characters = [];

    /// <summary>The guild whose vault counts, once there is one.</summary>
    public Guid Guild { get; set; }

    /// <summary>Gold that left the world for good: fees, tax and postage.</summary>
    public long Sunk { get; set; }

    /// <summary>Counts what <paramref name="previous"/> counted, on the next server of the same database.</summary>
    public void CarryOver(GoodsCount previous)
    {
        foreach ((Guid id, (string Name, ulong Connection) who) in previous._characters)
        {
            _characters[id] = who;
        }

        this.Guild = previous.Guild;
        this.Sunk = previous.Sunk;
    }

    public void Track(Guid characterId, string name, ulong connection) => _characters[characterId] = (name, connection);

    /// <summary>Every holding, one line each, and the sum of all of them.</summary>
    public async Task<(List<string> Lines, SortedDictionary<uint, long> Sum)> ReadAsync(WorldDirectory directory)
    {
        List<string> lines = [];
        SortedDictionary<uint, long> sum = [];
        void Add(uint item, long amount)
        {
            if (amount != 0L)
            {
                sum[item] = sum.GetValueOrDefault(item) + amount;
            }
        }

        const uint Gold = 0U;
        foreach ((Guid id, (string name, ulong connection)) in _characters.OrderBy(c => c.Value.Name, StringComparer.Ordinal))
        {
            (List<(int Slot, ItemSlot Item)> bag, long gold, string where) = await this.HeldByAsync(directory, id, connection).ConfigureAwait(false);
            foreach ((int _, ItemSlot item) in bag)
            {
                Add(item.ItemId, item.Quantity);
            }

            Add(Gold, gold);
            lines.Add($"{name} {where} gold={gold} bag=[{string.Join(' ', bag.Select(s => $"{s.Slot}:{s.Item.ItemId}x{s.Item.Quantity}"))}]");

            IReadOnlyList<AuctionListingRecord> listings = await stores.Auction.ListBySellerAsync(id).ConfigureAwait(false);
            foreach (AuctionListingRecord listing in listings)
            {
                Add(listing.Item.ItemId, listing.Item.Quantity);
                lines.Add($"{name} listing {listing.Item.ItemId}x{listing.Item.Quantity} price={listing.Price}");
            }

            foreach (AuctionClaimRecord claim in await stores.Auction.ListClaimsAsync(id, Every).ConfigureAwait(false))
            {
                Add(claim.Item.ItemId, claim.Item.Quantity);
                Add(Gold, claim.Gold);
                lines.Add($"{name} claim {claim.Item.ItemId}x{claim.Item.Quantity} gold={claim.Gold}");
            }

            MailInbox inbox = await stores.Mail.ListAsync(id, 0, Every, time.GetUtcNow().ToUnixTimeMilliseconds()).ConfigureAwait(false);
            foreach (MailRecord letter in inbox.Mails.Where(m => m.HasContents))
            {
                foreach (ItemSlot item in letter.Items)
                {
                    Add(item.ItemId, item.Quantity);
                }

                Add(Gold, letter.Gold);
                lines.Add($"{name} letter gold={letter.Gold} items=[{string.Join(' ', letter.Items.Select(i => $"{i.ItemId}x{i.Quantity}"))}]");
            }
        }

        foreach (AuthoritativeWorld world in directory.Worlds)
        {
            foreach (GroundDrop drop in world.LyingLoot.Entries)
            {
                Add(drop.Item.ItemId, drop.Item.Quantity);
                Add(Gold, drop.CurrencyAmount);
                lines.Add($"ground {drop.Item.ItemId}x{drop.Item.Quantity} gold={drop.CurrencyAmount}");
            }
        }

        if (this.Guild != Guid.Empty)
        {
            GuildVaultRecord vault = await stores.GuildVault.LoadAsync(this.Guild).ConfigureAwait(false);
            foreach (GuildVaultSlotRecord slot in vault.Slots.OrderBy(s => s.Slot))
            {
                Add(slot.Item.ItemId, slot.Item.Quantity);
                lines.Add($"vault {slot.Slot}:{slot.Item.ItemId}x{slot.Item.Quantity}");
            }

            Add(Gold, vault.Donated);
            lines.Add($"vault donated={vault.Donated}");
        }

        Add(Gold, this.Sunk);
        return (lines, sum);
    }

    private async Task<(List<(int Slot, ItemSlot Item)> Bag, long Gold, string Where)> HeldByAsync(
        WorldDirectory directory, Guid id, ulong connection)
    {
        List<(ushort SlotIndex, ItemSlot Slot)> live = [];
        AuthoritativeWorld? world = directory.Worlds.FirstOrDefault(
            w => w.Players.TryGetByConnection(connection, out PlayerState? state) && state.SourceCharacter.Id == id);
        if (world is not null && directory.TryGetInventorySnapshot(connection, live))
        {
            _ = world.TryGetPurse(connection, out long held, out _);
            _ = world.Players.TryGetByConnection(connection, out PlayerState? player);
            return (
                [.. live.Where(s => !s.Slot.IsEmpty).Select(s => ((int)s.SlotIndex, s.Slot))],
                held,
                $"here seq={player!.Wallet.Sequence} locked={world.IsBagLocked(connection)}");
        }

        using PersistenceStores fresh = database.Open();
        CharacterRecord record = (await fresh.Characters.FindByIdAsync(id).ConfigureAwait(false))!;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        if (!InventoryBinaryCodec.TryDeserializeInto(record.InventoryBlob, bag))
        {
            throw new InvalidOperationException("The saved bag cannot be read.");
        }

        return (
            [.. Enumerable.Range(0, bag.Capacity).Where(i => !bag.GetSlot(i).IsEmpty).Select(i => (i, bag.GetSlot(i)))],
            record.Gold,
            "saved");
    }
}
