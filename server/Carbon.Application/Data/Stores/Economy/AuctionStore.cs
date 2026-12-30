// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Data.Tables.Economy;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Economy;

/// <summary>Auction house over <c>Nalix.Database</c> (tables <c>auction_listings</c>, <c>auction_claims</c>, ADR-086).</summary>
public sealed class AuctionStore
{
    private const byte StateActive = 0;
    private const byte StateSold = 1;
    private const byte StateExpired = 2;
    private const byte StateCancelled = 3;

    private readonly CarbonDatabase _database;
    private long _nextListingId;

    internal AuctionStore(CarbonDatabase database) => _database = database;

    /// <summary>Marks expired active listings and creates return item claims for their sellers.</summary>
    public Task ExpireAsync(long nowUnixMs, CancellationToken ct = default)
    {
        bool hasExpiring = _database.Read(nowUnixMs, static (snap, now) =>
        {
            foreach (AuctionListing _ in snap.QueryRange<long, AuctionListing, (byte, long, long)>(
                AuctionListing.IndexByStateAndExpiresAtMsAndListingId,
                (StateActive, long.MinValue, long.MinValue),
                (StateActive, now, long.MaxValue)))
            {
                return true;
            }

            return false;
        });

        if (!hasExpiring)
        {
            return Task.CompletedTask;
        }

        return _database.WriteAsync("auction_listings", "UPDATE", nowUnixMs, static (tx, now) =>
        {
            TableSet<long, AuctionListing> listings = tx.Table<long, AuctionListing>();
            TableSet<long, AuctionClaim> claims = tx.Table<long, AuctionClaim>();
            List<AuctionListing> expired = [];
            foreach (AuctionListing row in listings.QueryRange(
                AuctionListing.IndexByStateAndExpiresAtMsAndListingId,
                (StateActive, long.MinValue, long.MinValue),
                (StateActive, now, long.MaxValue)))
            {
                expired.Add(row);
            }

            for (int i = 0; i < expired.Count; i++)
            {
                AuctionListing row = expired[i];
                row.State = StateExpired;
                _ = listings.Update(in row);
                _ = claims.Insert(CreateItemClaim(in row, row.SellerId, gold: 0L, now));
            }
        }, ct);
    }

    /// <summary>Searches active non-expired listings matching <paramref name="filter"/>.</summary>
    public Task<AuctionSearchResult> SearchAsync(AuctionFilter filter, long nowUnixMs, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        return Task.FromResult(_database.Read((filter, nowUnixMs), static (snap, state) =>
        {
            int skip = state.filter.Page * AuctionLimits.PageSize;
            int take = AuctionLimits.PageSize;
            int total = 0;
            List<AuctionListingRecord> page = new(take);

            RangeRowCursor<AuctionListing, (byte, long, long)> cursor = state.filter.Sort switch
            {
                AuctionSort.PriceAscending => snap.QueryRange<long, AuctionListing, (byte, long, long)>(
                    AuctionListing.IndexByStateAndPriceAndListingId,
                    (StateActive, long.MinValue, long.MinValue),
                    (StateActive, long.MaxValue, long.MaxValue)),
                AuctionSort.PriceDescending => snap.QueryRange<long, AuctionListing, (byte, long, long)>(
                    AuctionListing.IndexByStateAndNegatedPriceAndListingId,
                    (StateActive, long.MinValue, long.MinValue),
                    (StateActive, long.MaxValue, long.MaxValue)),
                AuctionSort.EndingSoon or _ => snap.QueryRange<long, AuctionListing, (byte, long, long)>(
                    AuctionListing.IndexByStateAndExpiresAtMsAndListingId,
                    (StateActive, state.nowUnixMs + 1L, long.MinValue),
                    (StateActive, long.MaxValue, long.MaxValue)),
            };

            HashSet<uint>? itemFilter = state.filter.ItemIds.Count > 0 ? [.. state.filter.ItemIds] : null;
            foreach (AuctionListing row in cursor)
            {
                if (row.ExpiresAtMs <= state.nowUnixMs)
                {
                    continue;
                }

                if (state.filter.Category != ItemCategory.None && row.Category != (byte)state.filter.Category)
                {
                    continue;
                }

                if (state.filter.Tier != AuctionLimits.Any && row.Tier != state.filter.Tier)
                {
                    continue;
                }

                if (itemFilter is not null && !itemFilter.Contains(row.ItemId))
                {
                    continue;
                }

                if (total >= skip && page.Count < take)
                {
                    page.Add(ToListingRecord(in row));
                }

                total++;
            }

            return new AuctionSearchResult(total, page);
        }));
    }

    /// <summary>Finds an active listing by id.</summary>
    public Task<AuctionListingRecord?> FindAsync(long listingId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read(listingId, static (snap, id) =>
            snap.TryFindByKey<long, AuctionListing>(id, out AuctionListing row) && row.State == StateActive
                ? ToListingRecord(in row)
                : null));
    }

    /// <summary>Lists all active listings owned by <paramref name="characterId"/> ordered by expiry then id.</summary>
    public Task<IReadOnlyList<AuctionListingRecord>> ListBySellerAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<AuctionListingRecord>>(_database.Read(characterId, static (snap, seller) =>
        {
            List<AuctionListingRecord> rows = [];
            foreach (AuctionListing row in snap.QueryIndex<long, AuctionListing, (Guid, byte)>(
                AuctionListing.IndexBySellerIdAndState, (seller, StateActive)))
            {
                rows.Add(ToListingRecord(in row));
            }

            rows.Sort(static (a, b) =>
            {
                int cmp = a.ExpiresAtUnixMs.CompareTo(b.ExpiresAtUnixMs);
                return cmp != 0 ? cmp : a.ListingId.CompareTo(b.ListingId);
            });
            return rows;
        }));
    }

    /// <summary>Finds an unclaimed auction claim for <paramref name="characterId"/>.</summary>
    public Task<AuctionClaimRecord?> FindClaimAsync(Guid characterId, long listingId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read((characterId, listingId), static (snap, state) =>
            snap.TryFindByKey<long, AuctionClaim>(state.listingId, out AuctionClaim row) &&
            row.CharacterId == state.characterId &&
            !row.IsClaimed
                ? new AuctionClaimRecord(row.ListingId, row.Gold, ToItemSlot(in row))
                : null));
    }

    /// <summary>Lists up to <paramref name="limit"/> unclaimed auction claims for <paramref name="characterId"/>.</summary>
    public Task<IReadOnlyList<AuctionClaimRecord>> ListClaimsAsync(Guid characterId, int limit, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<AuctionClaimRecord>>(_database.Read((characterId, limit), static (snap, state) =>
        {
            List<AuctionClaimRecord> rows = [];
            foreach (AuctionClaim row in snap.QueryRange<long, AuctionClaim, (Guid, bool, long)>(
                AuctionClaim.IndexByCharacterIdAndIsClaimedAndCreatedAtMs,
                (state.characterId, false, long.MinValue),
                (state.characterId, false, long.MaxValue)))
            {
                rows.Add(new AuctionClaimRecord(row.ListingId, row.Gold, ToItemSlot(in row)));
                if (rows.Count >= state.limit)
                {
                    break;
                }
            }

            return rows;
        }));
    }

    /// <summary>Deletes closed listings and collected claims older than <paramref name="finishedBeforeUnixMs"/>.</summary>
    public Task SweepAsync(long finishedBeforeUnixMs, CancellationToken ct = default) =>
        _database.WriteAsync("auction_listings", "DELETE", (db: _database, finishedBeforeUnixMs), static (tx, state) =>
        {
            state.db.ThrowIfTableBlocked("auction_claims", "DELETE");
            long before = state.finishedBeforeUnixMs;
            TableSet<long, AuctionListing> listings = tx.Table<long, AuctionListing>();
            for (byte s = StateSold; s <= StateCancelled; s++)
            {
                _ = listings.ExecuteDeleteByRange(
                    AuctionListing.IndexByStateAndExpiresAtMsAndListingId,
                    (s, long.MinValue, long.MinValue),
                    (s, before, long.MaxValue));
            }

            TableSet<long, AuctionClaim> claims = tx.Table<long, AuctionClaim>();
            List<long> dropClaims = [];
            foreach (AuctionClaim c in claims.QueryRange(
                AuctionClaim.IndexByClaimedAtMs, 1L, before))
            {
                if (c.IsClaimed)
                {
                    dropClaims.Add(c.ListingId);
                }
            }

            for (int i = 0; i < dropClaims.Count; i++)
            {
                _ = claims.Delete(dropClaims[i]);
            }
        }, ct);

    /// <summary>Commits an auction create, buy, cancel, or claim together with the actor's character row atomically.</summary>
    public Task<AuctionResultCode> CommitAsync(AuctionCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);

        return _database.WriteAsync("auction_listings", "COMMIT", (store: this, commit), static (tx, state) =>
        {
            AuctionCommit c = state.commit;
            state.store._database.ThrowIfTableBlocked(
                c.Kind == AuctionRequestKind.Claim ? "auction_claims" : "auction_listings",
                c.Kind == AuctionRequestKind.Create ? "INSERT" : "UPDATE");
            if (c.Kind == AuctionRequestKind.Buy && c.SellerProceeds > 0L)
            {
                state.store._database.ThrowIfTableBlocked("auction_claims", "INSERT");
            }

            if (c.Kind == AuctionRequestKind.Cancel)
            {
                state.store._database.ThrowIfTableBlocked("auction_claims", "INSERT");
            }

            if (c.Character is not null)
            {
                state.store._database.ThrowIfTableBlocked("characters", "UPDATE");
            }

            TableSet<long, AuctionListing> listings = tx.Table<long, AuctionListing>();
            TableSet<long, AuctionClaim> claims = tx.Table<long, AuctionClaim>();
            AuctionListingRecord listing = c.Listing;

            switch (c.Kind)
            {
                case AuctionRequestKind.Create:
                    {
                        int activeCount = 0;
                        foreach (AuctionListing _ in listings.QueryIndex(
                            AuctionListing.IndexBySellerIdAndState, (listing.SellerId, StateActive)))
                        {
                            activeCount++;
                        }

                        if (activeCount >= c.MaxListings)
                        {
                            return AuctionResultCode.TooManyListings;
                        }

                        long assignedId = listing.ListingId != 0L
                            ? listing.ListingId
                            : state.store.AllocateListingId(listings);
                        _ = listings.Insert(ToListingRow(listing with { ListingId = assignedId }));
                        break;
                    }

                case AuctionRequestKind.Buy:
                    {
                        if (!listings.TryFindByKey(listing.ListingId, out AuctionListing existing) ||
                            existing.State != StateActive ||
                            existing.Price != listing.Price ||
                            existing.ExpiresAtMs <= c.NowUnixMs ||
                            existing.SellerAccount == c.ActorAccount)
                        {
                            return AuctionResultCode.ListingGone;
                        }

                        existing.State = StateSold;
                        _ = listings.Update(in existing);

                        if (c.SellerProceeds > 0L)
                        {
                            _ = claims.Insert(new AuctionClaim
                            {
                                ListingId = existing.ListingId,
                                CharacterId = existing.SellerId,
                                Gold = c.SellerProceeds,
                                CreatedAtMs = c.NowUnixMs,
                                IsClaimed = false,
                                ClaimedAtMs = 0L,
                            });
                        }

                        break;
                    }

                case AuctionRequestKind.Cancel:
                    {
                        if (!listings.TryFindByKey(listing.ListingId, out AuctionListing existing) ||
                            existing.State != StateActive ||
                            existing.ExpiresAtMs <= c.NowUnixMs ||
                            existing.SellerId != c.ActorId)
                        {
                            return AuctionResultCode.ListingGone;
                        }

                        existing.State = StateCancelled;
                        _ = listings.Update(in existing);
                        _ = claims.Insert(CreateItemClaim(in existing, existing.SellerId, gold: 0L, c.NowUnixMs));
                        break;
                    }

                case AuctionRequestKind.Claim:
                    {
                        if (!claims.TryFindByKey(listing.ListingId, out AuctionClaim existing) ||
                            existing.CharacterId != c.ActorId ||
                            existing.IsClaimed)
                        {
                            return AuctionResultCode.ListingGone;
                        }

                        existing.IsClaimed = true;
                        existing.ClaimedAtMs = c.NowUnixMs;
                        _ = claims.Update(in existing);
                        break;
                    }

                case AuctionRequestKind.Query:
                default:
                    return AuctionResultCode.Invalid;
            }

            if (c.Character is not null)
            {
                CharacterStore.WriteBatch(tx, [c.Character], ignoreMissing: false);
            }

            return AuctionResultCode.Ok;
        }, ct);
    }

    private static AuctionListing ToListingRow(AuctionListingRecord r) => new()
    {
        ListingId = r.ListingId,
        State = StateActive,
        SellerId = r.SellerId,
        SellerAccount = r.SellerAccount,
        SellerName = r.SellerName,
        Category = r.Category,
        Tier = r.Tier,
        Price = r.Price,
        NegatedPrice = unchecked(-r.Price),
        ExpiresAtMs = r.ExpiresAtUnixMs,
        ItemId = r.Item.ItemId,
        Quantity = r.Item.Quantity,
        InstanceId = r.Item.InstanceId,
        Durability = r.Item.Durability,
        UpgradeLevel = r.Item.UpgradeLevel,
        FreshnessSeconds = r.Item.FreshnessSeconds,
        EnchantLines = r.Item.Enchantments.PackedLines,
        EnchantCount = r.Item.Enchantments.AppliedCount,
        Sockets = r.Item.Sockets.Packed,
    };

    private static AuctionClaim CreateItemClaim(in AuctionListing listing, Guid ownerId, long gold, long nowUnixMs) => new()
    {
        ListingId = listing.ListingId,
        CharacterId = ownerId,
        Gold = gold,
        CreatedAtMs = nowUnixMs,
        IsClaimed = false,
        ClaimedAtMs = 0L,
        ItemId = listing.ItemId,
        Quantity = listing.Quantity,
        InstanceId = listing.InstanceId,
        Durability = listing.Durability,
        UpgradeLevel = listing.UpgradeLevel,
        FreshnessSeconds = listing.FreshnessSeconds,
        EnchantLines = listing.EnchantLines,
        EnchantCount = listing.EnchantCount,
        Sockets = listing.Sockets,
    };

    private static AuctionListingRecord ToListingRecord(in AuctionListing row) => new(
        row.ListingId,
        row.SellerId,
        row.SellerAccount,
        row.SellerName,
        new ItemSlot(
            row.ItemId,
            row.Quantity,
            row.InstanceId,
            row.Durability,
            row.UpgradeLevel,
            row.FreshnessSeconds,
            new ItemEnchantments(row.EnchantLines, row.EnchantCount),
            new ItemSockets(row.Sockets)),
        row.Category,
        row.Tier,
        row.Price,
        row.ExpiresAtMs);

    private static ItemSlot ToItemSlot(in AuctionClaim row) => new(
        row.ItemId,
        row.Quantity,
        row.InstanceId,
        row.Durability,
        row.UpgradeLevel,
        row.FreshnessSeconds,
        new ItemEnchantments(row.EnchantLines, row.EnchantCount),
        new ItemSockets(row.Sockets));

    private long AllocateListingId(TableSet<long, AuctionListing> listings)
    {
        if (_nextListingId == 0L)
        {
            long max = 0L;
            foreach (AuctionListing existing in listings.Scan())
            {
                if (existing.ListingId > max)
                {
                    max = existing.ListingId;
                }
            }

            _nextListingId = max;
        }

        return Interlocked.Increment(ref _nextListingId);
    }
}
