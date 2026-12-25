// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Contracts.Items;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Infrastructure.Persistence.Caching;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>
/// The auction house over plain ADO.NET (ADR-086; tables <c>auction_listings</c> and <c>auction_claims</c>). A listing leaves the active state by one conditional update, always the first write of its
/// transaction, so of two racing steps exactly one changes the row.
/// </summary>
public sealed class SqlAuctionStore : SqlCommitStore, IAuctionStore
{
    private const string ItemColumns = "item_id, quantity, instance_id, durability, upgrade_level, freshness_seconds, enchant_lines, enchant_count, sockets";

    private const string ListingColumns =
        "listing_id, seller_id, seller_account, seller_name, category, tier, price, expires_at_ms, " + ItemColumns;

    // An active listing that has run out stays in the table until the next sweep; reads skip it.
    private const string FindSql = "SELECT " + ListingColumns + " FROM auction_listings WHERE listing_id = @id AND state = 0;";

    private const string BySellerSql =
        "SELECT " + ListingColumns + " FROM auction_listings WHERE seller_id = @seller AND state = 0 ORDER BY expires_at_ms, listing_id;";

    private const string ClaimSql =
        "SELECT listing_id, gold, " + ItemColumns + " FROM auction_claims WHERE listing_id = @id AND character_id = @character AND claimed_op IS NULL;";

    private const string ClaimsSql =
        "SELECT listing_id, gold, " + ItemColumns +
        " FROM auction_claims WHERE character_id = @character AND claimed_op IS NULL ORDER BY created_at_ms, listing_id LIMIT @limit;";

    private const string ExpiringSql = "SELECT COUNT(*) FROM auction_listings WHERE state = 0 AND expires_at_ms <= @now;";

    private const string ExpireSql =
        "UPDATE auction_listings SET state = 2, closed_op = @op WHERE state = 0 AND expires_at_ms <= @now;";

    private const string ReturnItemsSql =
        "INSERT INTO auction_claims (listing_id, character_id, gold, created_at_ms, " + ItemColumns + ") " +
        "SELECT listing_id, seller_id, 0, @now, " + ItemColumns + " FROM auction_listings WHERE closed_op = @op;";

    private const string InsertSql =
        "INSERT INTO auction_listings (created_op, state, " + ListingColumns + ") VALUES (@op, 0, @id, @seller, @account, @name, " +
        "@category, @tier, @price, @expires, @item, @quantity, @instance, @durability, @upgrade, @freshness, @lines, @count, @sockets);";

    private const string ActiveCountSql = "SELECT COUNT(*) FROM auction_listings WHERE seller_id = @seller AND state = 0;";

    private const string SellSql =
        "UPDATE auction_listings SET state = 1, closed_op = @op " +
        "WHERE listing_id = @id AND state = 0 AND price = @price AND expires_at_ms > @now AND seller_account <> @account;";

    private const string SaleGoldSql =
        "INSERT INTO auction_claims (listing_id, character_id, gold, created_at_ms, " + ItemColumns + ") " +
        "SELECT listing_id, seller_id, @gold, @now, 0, 0, 0, 0, 0, 0, 0, 0, 0 FROM auction_listings WHERE listing_id = @id;";

    private const string CancelSql =
        "UPDATE auction_listings SET state = 3, closed_op = @op " +
        "WHERE listing_id = @id AND state = 0 AND expires_at_ms > @now AND seller_id = @seller;";

    private const string CollectSql =
        "UPDATE auction_claims SET claimed_op = @op WHERE listing_id = @id AND character_id = @character AND claimed_op IS NULL;";

    private const string CommittedSql =
        "SELECT (SELECT COUNT(*) FROM auction_listings WHERE created_op = @op OR closed_op = @op) + " +
        "(SELECT COUNT(*) FROM auction_claims WHERE claimed_op = @op);";

    private readonly CachedCharacterStore _characters;

    /// <summary>Initializes a new instance of the <see cref="SqlAuctionStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    /// <param name="characters">The character cache a commit keeps right.</param>
    public SqlAuctionStore(SqlDatabase database, CachedCharacterStore characters)
        : base(database) => _characters = characters ?? throw new ArgumentNullException(nameof(characters));

    /// <inheritdoc/>
    public async Task ExpireAsync(long nowUnixMs, CancellationToken ct = default)
    {
        // The usual sweep finds nothing: read first, so it takes no write lock.
        if (await this.ScalarAsync(ExpiringSql, ct, ("@now", nowUnixMs)).ConfigureAwait(false) == 0L)
        {
            return;
        }

        object op = this.Database.IdValue(Guid.NewGuid());
        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await ExecuteAsync(conn, tx, ExpireSql, ct, ("@op", op), ("@now", nowUnixMs)).ConfigureAwait(false);
        _ = await ExecuteAsync(conn, tx, ReturnItemsSql, ct, ("@op", op), ("@now", nowUnixMs)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<AuctionSearchResult> SearchAsync(AuctionFilter filter, long nowUnixMs, CancellationToken ct = default)
    {
        List<(string Name, object Value)> parameters = [("@now", nowUnixMs)];
        StringBuilder where = new(" FROM auction_listings WHERE state = 0 AND expires_at_ms > @now");
        if (filter.Category != AuctionLimits.Any)
        {
            _ = where.Append(" AND category = @category");
            parameters.Add(("@category", (int)filter.Category));
        }

        if (filter.Tier != AuctionLimits.Any)
        {
            _ = where.Append(" AND tier = @tier");
            parameters.Add(("@tier", (int)filter.Tier));
        }

        if (filter.ItemIds.Count > 0)
        {
            _ = where.Append(" AND item_id IN (");
            for (int i = 0; i < filter.ItemIds.Count; i++)
            {
                string name = "@i" + i.ToString(CultureInfo.InvariantCulture);
                _ = where.Append(i == 0 ? string.Empty : ", ").Append(name);
                parameters.Add((name, (int)filter.ItemIds[i]));
            }

            _ = where.Append(')');
        }

        int total = (int)await this.ScalarAsync("SELECT COUNT(*)" + where + ";", ct, [.. parameters]).ConfigureAwait(false);
        string order = filter.Sort switch
        {
            AuctionSort.PriceAscending => "price ASC",
            AuctionSort.PriceDescending => "price DESC",
            AuctionSort.EndingSoon or _ => "expires_at_ms ASC",
        };
        parameters.Add(("@limit", AuctionLimits.PageSize));
        parameters.Add(("@offset", (long)filter.Page * AuctionLimits.PageSize));
        string sql = "SELECT " + ListingColumns + where + " ORDER BY " + order + ", listing_id LIMIT @limit OFFSET @offset;";
        return new AuctionSearchResult(total, await this.ListingsAsync(sql, ct, [.. parameters]).ConfigureAwait(false));
    }

    /// <inheritdoc/>
    public async Task<AuctionListingRecord?> FindAsync(long listingId, CancellationToken ct = default)
    {
        IReadOnlyList<AuctionListingRecord> rows = await this.ListingsAsync(FindSql, ct, ("@id", listingId)).ConfigureAwait(false);
        return rows.Count == 0 ? null : rows[0];
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<AuctionListingRecord>> ListBySellerAsync(Guid characterId, CancellationToken ct = default) =>
        this.ListingsAsync(BySellerSql, ct, ("@seller", this.Database.IdValue(characterId)));

    /// <inheritdoc/>
    public async Task<AuctionClaimRecord?> FindClaimAsync(Guid characterId, long listingId, CancellationToken ct = default)
    {
        IReadOnlyList<AuctionClaimRecord> rows = await this.ClaimRowsAsync(
            ClaimSql, ct, ("@id", listingId), ("@character", this.Database.IdValue(characterId))).ConfigureAwait(false);
        return rows.Count == 0 ? null : rows[0];
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<AuctionClaimRecord>> ListClaimsAsync(Guid characterId, int limit, CancellationToken ct = default) =>
        this.ClaimRowsAsync(ClaimsSql, ct, ("@character", this.Database.IdValue(characterId)), ("@limit", limit));

    /// <inheritdoc/>
    public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) =>
        this.IsOperationCommittedAsync(CommittedSql, operationId, ct);

    /// <inheritdoc/>
    public async Task<AuctionResultCode> CommitAsync(AuctionCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        object op = this.Database.IdValue(commit.OperationId);
        AuctionListingRecord listing = commit.Listing;
        using CharacterRowCommit row = new(this.Database, _characters, commit.Character is null ? [] : [commit.Character]);
        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        // Leaving without CommitAsync rolls everything back.
        await this.LockOperationAsync(conn, tx, commit.OperationId, ct).ConfigureAwait(false);
        switch (commit.Kind)
        {
            case AuctionRequestKind.Create:
                await this.InsertAsync(conn, tx, op, listing, ct).ConfigureAwait(false);
                DbCommand count = SqlStatements.Command(conn, tx, ActiveCountSql, ("@seller", this.Database.IdValue(listing.SellerId)));
                await using (ConfiguredAsyncDisposable countScope = count.ConfigureAwait(false))
                {
                    if (Convert.ToInt64(await count.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) > commit.MaxListings)
                    {
                        return AuctionResultCode.TooManyListings;
                    }
                }

                break;

            case AuctionRequestKind.Buy:
                if (await ExecuteAsync(
                    conn,
                    tx,
                    SellSql,
                    ct,
                    ("@op", op),
                    ("@id", listing.ListingId),
                    ("@price", listing.Price),
                    ("@now", commit.NowUnixMs),
                    ("@account", this.Database.IdValue(commit.ActorAccount))).ConfigureAwait(false) != 1)
                {
                    return AuctionResultCode.ListingGone;
                }

                if (commit.SellerProceeds > 0L)
                {
                    _ = await ExecuteAsync(
                        conn, tx, SaleGoldSql, ct, ("@gold", commit.SellerProceeds), ("@now", commit.NowUnixMs), ("@id", listing.ListingId))
                        .ConfigureAwait(false);
                }

                break;

            case AuctionRequestKind.Cancel:
                if (await ExecuteAsync(
                    conn, tx, CancelSql, ct, ("@op", op), ("@id", listing.ListingId), ("@now", commit.NowUnixMs), ("@seller", this.Database.IdValue(commit.ActorId)))
                    .ConfigureAwait(false) != 1)
                {
                    return AuctionResultCode.ListingGone;
                }

                _ = await ExecuteAsync(conn, tx, ReturnItemsSql, ct, ("@op", op), ("@now", commit.NowUnixMs)).ConfigureAwait(false);
                break;

            case AuctionRequestKind.Claim:
                if (await ExecuteAsync(
                    conn, tx, CollectSql, ct, ("@op", op), ("@id", listing.ListingId), ("@character", this.Database.IdValue(commit.ActorId)))
                    .ConfigureAwait(false) != 1)
                {
                    return AuctionResultCode.ListingGone;
                }

                break;

            case AuctionRequestKind.Query:
            default:
                return AuctionResultCode.Invalid;
        }

        await row.WriteAsync(conn, tx, ct).ConfigureAwait(false);
        await row.CommitAsync(tx, ct).ConfigureAwait(false);
        return AuctionResultCode.Ok;
    }

    private static ItemSlot ReadItem(DbDataReader reader, int first) => new(
        (uint)Number(reader, first),
        (int)Number(reader, first + 1),
        unchecked((ulong)Number(reader, first + 2)),
        Convert.ToSingle(reader.GetValue(first + 3), CultureInfo.InvariantCulture),
        (byte)Number(reader, first + 4),
        Convert.ToSingle(reader.GetValue(first + 5), CultureInfo.InvariantCulture),
        new ItemEnchantments(unchecked((ulong)Number(reader, first + 6)), (byte)Number(reader, first + 7)),
        new ItemSockets((ushort)Number(reader, first + 8)));

    private async Task InsertAsync(DbConnection conn, DbTransaction tx, object op, AuctionListingRecord listing, CancellationToken ct)
    {
        ItemSlot item = listing.Item;
        _ = await ExecuteAsync(
            conn,
            tx,
            InsertSql,
            ct,
            ("@op", op),
            ("@id", listing.ListingId),
            ("@seller", this.Database.IdValue(listing.SellerId)),
            ("@account", this.Database.IdValue(listing.SellerAccount)),
            ("@name", listing.SellerName),
            ("@category", (int)listing.Category),
            ("@tier", (int)listing.Tier),
            ("@price", listing.Price),
            ("@expires", listing.ExpiresAtUnixMs),
            ("@item", (int)item.ItemId),
            ("@quantity", item.Quantity),
            ("@instance", unchecked((long)item.InstanceId)),
            ("@durability", item.Durability),
            ("@upgrade", (int)item.UpgradeLevel),
            ("@freshness", item.FreshnessSeconds),
            ("@lines", unchecked((long)item.Enchantments.PackedLines)),
            ("@count", (int)item.Enchantments.AppliedCount),
            ("@sockets", (int)item.Sockets.Packed)).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<AuctionListingRecord>> ListingsAsync(
        string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<AuctionListingRecord> rows = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            rows.Add(new AuctionListingRecord(
                Number(reader, 0),
                SqlStatements.ReadId(reader, 1),
                SqlStatements.ReadId(reader, 2),
                reader.GetString(3),
                ReadItem(reader, 8),
                (byte)Number(reader, 4),
                (byte)Number(reader, 5),
                Number(reader, 6),
                Number(reader, 7)));
        }

        return rows;
    }

    private async Task<IReadOnlyList<AuctionClaimRecord>> ClaimRowsAsync(
        string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<AuctionClaimRecord> rows = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            rows.Add(new AuctionClaimRecord(Number(reader, 0), Number(reader, 1), ReadItem(reader, 2)));
        }

        return rows;
    }
}
