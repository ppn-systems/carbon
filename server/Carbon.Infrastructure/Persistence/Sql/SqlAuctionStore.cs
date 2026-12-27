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
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Inventory;
using Carbon.Infrastructure.Persistence.Caching;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>
/// The auction house over plain ADO.NET (ADR-086; tables <c>auction_listings</c> and <c>auction_claims</c>). A listing leaves the active state by one conditional update, always the first write of its
/// transaction, so of two racing steps exactly one changes the row.
/// </summary>
public sealed class SqlAuctionStore : SqlCommitStore, IAuctionStore
{
    private const string ListingColumns =
        "listing_id, seller_id, seller_account, seller_name, category, tier, price, expires_at_ms, " + ItemColumns.List;

    // An active listing that has run out stays in the table until the next sweep; reads skip it.
    private const string FindSql = "SELECT " + ListingColumns + " FROM auction_listings WHERE listing_id = @id AND state = 0;";

    private const string BySellerSql =
        "SELECT " + ListingColumns + " FROM auction_listings WHERE seller_id = @seller AND state = 0 ORDER BY expires_at_ms, listing_id;";

    private const string ClaimSql =
        "SELECT listing_id, gold, " + ItemColumns.List + " FROM auction_claims WHERE listing_id = @id AND character_id = @character AND claimed_op IS NULL;";

    private const string ClaimsSql =
        "SELECT listing_id, gold, " + ItemColumns.List +
        " FROM auction_claims WHERE character_id = @character AND claimed_op IS NULL ORDER BY created_at_ms, listing_id LIMIT @limit;";

    private const string ExpiringSql = "SELECT COUNT(*) FROM auction_listings WHERE state = 0 AND expires_at_ms <= @now;";

    private const string ExpireSql =
        "UPDATE auction_listings SET state = 2, closed_op = @op WHERE state = 0 AND expires_at_ms <= @now;";

    private const string ReturnItemsSql =
        "INSERT INTO auction_claims (listing_id, character_id, gold, created_at_ms, " + ItemColumns.List + ") " +
        "SELECT listing_id, seller_id, 0, @now, " + ItemColumns.List + " FROM auction_listings WHERE closed_op = @op;";

    private const string InsertSql =
        "INSERT INTO auction_listings (created_op, state, " + ListingColumns + ") VALUES (@op, 0, @id, @seller, @account, @name, " +
        "@category, @tier, @price, @expires, " + ItemColumns.Values + ");";

    private const string ActiveCountSql = "SELECT COUNT(*) FROM auction_listings WHERE seller_id = @seller AND state = 0;";

    private const string SellSql =
        "UPDATE auction_listings SET state = 1, closed_op = @op " +
        "WHERE listing_id = @id AND state = 0 AND price = @price AND expires_at_ms > @now AND seller_account <> @account;";

    private const string SaleGoldSql =
        "INSERT INTO auction_claims (listing_id, character_id, gold, created_at_ms, " + ItemColumns.List + ") " +
        "SELECT listing_id, seller_id, @gold, @now, 0, 0, 0, 0, 0, 0, 0, 0, 0 FROM auction_listings WHERE listing_id = @id;";

    private const string CancelSql =
        "UPDATE auction_listings SET state = 3, closed_op = @op " +
        "WHERE listing_id = @id AND state = 0 AND expires_at_ms > @now AND seller_id = @seller;";

    private const string CollectSql =
        "UPDATE auction_claims SET claimed_op = @op, claimed_at_ms = @now WHERE listing_id = @id AND character_id = @character AND claimed_op IS NULL;";

    // What has ended: a closed listing is counted from when it would have run out, a claim from when it was collected.
    private const string DropListingsSql = "DELETE FROM auction_listings WHERE state IN (1, 2, 3) AND expires_at_ms <= @before;";

    private const string DropClaimsSql = "DELETE FROM auction_claims WHERE claimed_at_ms <= @before;";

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
        if (await this.Database.NumberAsync(ExpiringSql, ct, ("@now", nowUnixMs)).ConfigureAwait(false) == 0L)
        {
            return;
        }

        object op = this.Database.IdValue(Guid.NewGuid());
        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, ExpireSql, ct, ("@op", op), ("@now", nowUnixMs)).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, ReturnItemsSql, ct, ("@op", op), ("@now", nowUnixMs)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<AuctionSearchResult> SearchAsync(AuctionFilter filter, long nowUnixMs, CancellationToken ct = default)
    {
        List<(string Name, object Value)> parameters = [("@now", nowUnixMs)];
        StringBuilder where = new(" FROM auction_listings WHERE state = 0 AND expires_at_ms > @now");
        if (filter.Category != ItemCategory.None)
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

        int total = (int)await this.Database.NumberAsync("SELECT COUNT(*)" + where + ";", ct, [.. parameters]).ConfigureAwait(false);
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
    public async Task SweepAsync(long finishedBeforeUnixMs, CancellationToken ct = default)
    {
        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, DropListingsSql, ct, ("@before", finishedBeforeUnixMs)).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, DropClaimsSql, ct, ("@before", finishedBeforeUnixMs)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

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
                if (await SqlStatements.NumberAsync(conn, tx, ActiveCountSql, ct, ("@seller", this.Database.IdValue(listing.SellerId))).ConfigureAwait(false)
                    > commit.MaxListings)
                {
                    return AuctionResultCode.TooManyListings;
                }

                break;

            case AuctionRequestKind.Buy:
                if (await SqlStatements.ExecuteAsync(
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
                    _ = await SqlStatements.ExecuteAsync(
                        conn, tx, SaleGoldSql, ct, ("@gold", commit.SellerProceeds), ("@now", commit.NowUnixMs), ("@id", listing.ListingId))
                        .ConfigureAwait(false);
                }

                break;

            case AuctionRequestKind.Cancel:
                if (await SqlStatements.ExecuteAsync(
                    conn, tx, CancelSql, ct, ("@op", op), ("@id", listing.ListingId), ("@now", commit.NowUnixMs), ("@seller", this.Database.IdValue(commit.ActorId)))
                    .ConfigureAwait(false) != 1)
                {
                    return AuctionResultCode.ListingGone;
                }

                _ = await SqlStatements.ExecuteAsync(conn, tx, ReturnItemsSql, ct, ("@op", op), ("@now", commit.NowUnixMs)).ConfigureAwait(false);
                break;

            case AuctionRequestKind.Claim:
                if (await SqlStatements.ExecuteAsync(
                    conn, tx, CollectSql, ct, ("@op", op), ("@now", commit.NowUnixMs), ("@id", listing.ListingId),
                    ("@character", this.Database.IdValue(commit.ActorId)))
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

    private static AuctionListingRecord ReadListing(DbDataReader reader) => new(
        reader.Number(0),
        reader.ReadId(1),
        reader.ReadId(2),
        reader.GetString(3),
        ItemColumns.Read(reader, 8),
        (byte)reader.Number(4),
        (byte)reader.Number(5),
        reader.Number(6),
        reader.Number(7));

    private static AuctionClaimRecord ReadClaim(DbDataReader reader) => new(reader.Number(0), reader.Number(1), ItemColumns.Read(reader, 2));

    private Task InsertAsync(DbConnection conn, DbTransaction tx, object op, AuctionListingRecord listing, CancellationToken ct) =>
        SqlStatements.ExecuteAsync(
            conn,
            tx,
            InsertSql,
            ct,
            [
                ("@op", op),
                ("@id", listing.ListingId),
                ("@seller", this.Database.IdValue(listing.SellerId)),
                ("@account", this.Database.IdValue(listing.SellerAccount)),
                ("@name", listing.SellerName),
                ("@category", (int)listing.Category),
                ("@tier", (int)listing.Tier),
                ("@price", listing.Price),
                ("@expires", listing.ExpiresAtUnixMs),
                .. ItemColumns.Parameters(listing.Item),
            ]);

    private async Task<IReadOnlyList<AuctionListingRecord>> ListingsAsync(
        string sql, CancellationToken ct, params (string Name, object Value)[] parameters) =>
        await this.Database.RowsAsync(sql, ReadListing, ct, parameters).ConfigureAwait(false);

    private async Task<IReadOnlyList<AuctionClaimRecord>> ClaimRowsAsync(
        string sql, CancellationToken ct, params (string Name, object Value)[] parameters) =>
        await this.Database.RowsAsync(sql, ReadClaim, ct, parameters).ConfigureAwait(false);
}
