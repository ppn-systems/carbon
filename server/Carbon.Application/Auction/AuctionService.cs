// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Data.Stores.Economy;
using Carbon.Contracts.Items.Auctions;
using Carbon.Economy.Auction;
using Carbon.Economy.Config;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Auction;

/// <summary>
/// The auction house (ADR-086). Every request runs off the tick: expire what ran out, let the world tick apply the player's
/// side, commit listing, claim box and character in one transaction, let the tick finish, then answer. No world lock is
/// ever held here.
/// </summary>
public sealed partial class AuctionService : IAuctionService
{
    private readonly AuctionStore _store;
    private readonly IPreparedStepWorld<AuctionTicket> _world;
    private readonly IAuctionOutboundSink _sink;
    private readonly Func<AuctionConfig> _config;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="AuctionService"/> class.</summary>
    public AuctionService(
        AuctionStore store,
        IPreparedStepWorld<AuctionTicket> world,
        IAuctionOutboundSink sink,
        Func<AuctionConfig> config,
        ILogger logger,
        TimeProvider? time = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async ValueTask QueryAsync(ulong connectionId, AuctionFilter filter)
    {
        try
        {
            if (filter.Sort > AuctionSort.PriceDescending || !Enum.IsDefined(filter.Category) || filter.Page < 0)
            {
                this.Reply(connectionId, AuctionRequestKind.Query, AuctionResultCode.Invalid);
                return;
            }

            AuctionTicket who = new() { ConnectionId = connectionId, Kind = AuctionRequestKind.Query };
            await _world.PrepareAsync(who).ConfigureAwait(false);
            if (who.Result != AuctionResultCode.Ok)
            {
                this.Reply(connectionId, AuctionRequestKind.Query, who.Result);
                return;
            }

            long now = this.Now();
            await _store.ExpireAsync(now).ConfigureAwait(false);
            AuctionSearchResult result = await _store.SearchAsync(filter, now).ConfigureAwait(false);
            _sink.SendListAuctionsReply(connectionId, filter.Page, result, who.AccountId, now);
            await this.SendOwnAsync(connectionId, who.CharacterId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, AuctionRequestKind.Query, ex);
            this.Reply(connectionId, AuctionRequestKind.Query, AuctionResultCode.StorageFailed);
        }
    }

    /// <inheritdoc/>
    public async ValueTask CreateAsync(ulong connectionId, int bagSlot, ushort expectedItemId, int expectedQuantity, long price)
    {
        AuctionConfig config = _config();
        if (!AuctionRules.IsPriceAllowed(config, price))
        {
            this.Reply(connectionId, AuctionRequestKind.Create, AuctionResultCode.PriceOutOfRange);
            return;
        }

        try
        {
            await _store.ExpireAsync(this.Now()).ConfigureAwait(false);
            long id = Random.Shared.NextInt64(1L, long.MaxValue);
            AuctionTicket ticket = new()
            {
                ConnectionId = connectionId,
                Kind = AuctionRequestKind.Create,
                BagSlot = bagSlot,
                ExpectedItemId = expectedItemId,
                ExpectedQuantity = expectedQuantity,
                Price = price,
                Fee = AuctionRules.Fee(config, price),
            };
            await this.RunAsync(
                ticket,
                id,
                now => new AuctionListingRecord(
                    id,
                    ticket.CharacterId,
                    ticket.AccountId,
                    ticket.CharacterName,
                    ticket.Listed,
                    ticket.Category,
                    ticket.Tier,
                    price,
                    now + (config.ListingHours * 3_600_000L)),
                proceeds: 0L,
                config.MaxListings).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, AuctionRequestKind.Create, ex);
            this.Reply(connectionId, AuctionRequestKind.Create, AuctionResultCode.StorageFailed);
        }
    }

    /// <inheritdoc/>
    public ValueTask BuyAsync(ulong connectionId, long listingId, long price) =>
        this.SettleAsync(connectionId, AuctionRequestKind.Buy, listingId, price);

    /// <inheritdoc/>
    public ValueTask CancelAsync(ulong connectionId, long listingId) =>
        this.SettleAsync(connectionId, AuctionRequestKind.Cancel, listingId, 0L);

    /// <inheritdoc/>
    public ValueTask ClaimAsync(ulong connectionId, long claimId) =>
        this.SettleAsync(connectionId, AuctionRequestKind.Claim, claimId, 0L);

    // Buying, cancelling and claiming move what is held for a listing or a claim, in one committed step.
    private async ValueTask SettleAsync(ulong connectionId, AuctionRequestKind action, long id, long price)
    {
        try
        {
            await _store.ExpireAsync(this.Now()).ConfigureAwait(false);
            AuctionConfig config = _config();
            AuctionListingRecord? listing = null;
            AuctionClaimRecord? claim = null;
            if (action == AuctionRequestKind.Claim)
            {
                // The claim is looked up by its owner, so the sender has to be known first.
                AuctionTicket who = new() { ConnectionId = connectionId, Kind = AuctionRequestKind.Query };
                await _world.PrepareAsync(who).ConfigureAwait(false);
                claim = who.Result == AuctionResultCode.Ok ? await _store.FindClaimAsync(who.CharacterId, id).ConfigureAwait(false) : null;
                if (claim is null)
                {
                    this.Reply(connectionId, action, who.Result == AuctionResultCode.Ok ? AuctionResultCode.ListingGone : who.Result);
                    return;
                }
            }
            else
            {
                listing = await _store.FindAsync(id).ConfigureAwait(false);
                if (listing is null)
                {
                    this.Reply(connectionId, action, AuctionResultCode.ListingGone);
                    return;
                }
            }

            AuctionTicket ticket = new()
            {
                ConnectionId = connectionId,
                Kind = action,
                Price = price,
                Listing = listing,
                Claim = claim,
            };
            await this.RunAsync(
                ticket,
                id,
                _ => listing ?? new AuctionListingRecord(id, Guid.Empty, Guid.Empty, string.Empty, claim!.Item, 0, 0, 0L, 0L),
                proceeds: listing is null ? 0L : AuctionRules.Proceeds(config, listing.Price),
                config.MaxListings).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, action, ex);
            this.Reply(connectionId, action, AuctionResultCode.StorageFailed);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Auction {Request} failed.")]
    private static partial void LogFailure(ILogger logger, AuctionRequestKind request, Exception ex);

    // ADR-086 D9, as ADR-059 D8: one line per completed transaction.
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Auction {Kind}: character {CharacterId}, listing {ListingId}, item {ItemId} x{Quantity}, price {Price}, fee {Fee}, gold claimed {Claimed}.")]
    private static partial void LogDone(
        ILogger logger, AuctionRequestKind kind, Guid characterId, long listingId, uint itemId, int quantity, long price, long fee, long claimed);

    private async Task RunAsync(AuctionTicket ticket, long id, Func<long, AuctionListingRecord> listing, long proceeds, int maxListings)
    {
        await _world.PrepareAsync(ticket).ConfigureAwait(false);
        if (ticket.Result != AuctionResultCode.Ok)
        {
            this.Reply(ticket.ConnectionId, ticket.Kind, ticket.Result);
            return;
        }

        AuctionResultCode result = AuctionResultCode.StorageFailed;
        AuctionListingRecord? record = null;
        try
        {
            // A cancel holds nothing: there are no older saves to wait for and no record to write.
            await (ticket.Held?.PriorWrites ?? Task.CompletedTask).ConfigureAwait(false);
            long now = this.Now();
            record = listing(now);
            AuctionCommit commit = new(
                Guid.NewGuid(), ticket.Kind, ticket.Held?.Record, record, ticket.CharacterId, ticket.AccountId, proceeds, maxListings, now);
            result = await this.CommitAsync(commit).ConfigureAwait(false);
        }
        finally
        {
            await _world.CompleteAsync(ticket, result == AuctionResultCode.Ok).ConfigureAwait(false);
        }

        if (result == AuctionResultCode.Ok)
        {
            LogDone(
                _logger,
                ticket.Kind,
                ticket.CharacterId,
                id,
                record.Item.ItemId,
                record.Item.Quantity,
                record.Price,
                ticket.Fee,
                ticket.Claim?.Gold ?? 0L);
        }

        this.Reply(ticket.ConnectionId, ticket.Kind, result);

        // The change is saved: a failed reload must not turn the answer into "nothing moved".
        try
        {
            await this.SendOwnAsync(ticket.ConnectionId, ticket.CharacterId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, ticket.Kind, ex);
        }
    }

    /// <summary>Commits an auction operation directly to the in-process database.</summary>
    private async Task<AuctionResultCode> CommitAsync(AuctionCommit commit)
    {
        try
        {
            return await _store.CommitAsync(commit).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, commit.Kind, ex);
            return AuctionResultCode.StorageFailed;
        }
    }

    private async Task SendOwnAsync(ulong connectionId, Guid characterId)
    {
        AuctionConfig config = _config();
        IReadOnlyList<AuctionListingRecord> listings = await _store.ListBySellerAsync(characterId).ConfigureAwait(false);
        IReadOnlyList<AuctionClaimRecord> claims = await _store.ListClaimsAsync(characterId, AuctionLimits.MaxClaimsShown).ConfigureAwait(false);
        _sink.SendOwnAuctionsReply(
            connectionId,
            new AuctionOwnView(
                (byte)config.FeePercent,
                (byte)config.TaxPercent,
                config.MinFee,
                config.MinPrice,
                config.MaxPrice,
                (byte)config.MaxListings,
                listings,
                claims,
                this.Now()));
    }

    private long Now() => _time.GetUtcNow().ToUnixTimeMilliseconds();

    private void Reply(ulong connectionId, AuctionRequestKind request, AuctionResultCode result) =>
        _sink.SendAuctionOutcomeReply(connectionId, request, result);
}
