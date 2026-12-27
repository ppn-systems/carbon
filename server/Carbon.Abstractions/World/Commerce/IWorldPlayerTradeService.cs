// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Commerce;

/// <summary>
/// Player-to-player trade (ADR-059): requests, answers, offers and the Lock / Confirm / Cancel buttons. Each request is
/// queued and runs on the next world tick (ADR-017); the trade state it leaves goes to both players as a
/// <c>PlayerTradeChangedEvent</c>, so the outcome here only says whether the request was taken (<c>Ok</c>, with the
/// <c>PlayerTradeResult</c> in <see cref="WorldMutationOutcome.Revision"/>), or refused by the queue itself.
/// </summary>
public interface IWorldPlayerTradeService
{
    /// <summary>Queues asking the player <paramref name="targetNetworkId"/> to trade.</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="targetNetworkId">Network id of the player to trade with.</param>
    /// <returns>The outcome.</returns>
    ValueTask<WorldMutationOutcome> SubmitTradeRequestAsync(ulong connectionId, ulong targetNetworkId);

    /// <summary>Queues accepting or declining the request of <paramref name="requesterNetworkId"/>.</summary>
    /// <param name="connectionId">Answering player connection.</param>
    /// <param name="requesterNetworkId">Network id of the requesting player.</param>
    /// <param name="accept">Whether to accept.</param>
    /// <returns>The outcome.</returns>
    ValueTask<WorldMutationOutcome> SubmitTradeRespondAsync(ulong connectionId, ulong requesterNetworkId, bool accept);

    /// <summary>Queues replacing the player's whole offer in trade <paramref name="sessionId"/>.</summary>
    /// <param name="connectionId">Offering player connection.</param>
    /// <param name="sessionId">The trade.</param>
    /// <param name="gold">Gold offered.</param>
    /// <param name="bagSlots">Bag slot per line.</param>
    /// <param name="itemIds">Expected item per line.</param>
    /// <param name="quantities">Units per line.</param>
    /// <returns>The outcome.</returns>
    ValueTask<WorldMutationOutcome> SubmitTradeOfferAsync(ulong connectionId, uint sessionId, long gold, ushort[] bagSlots, ushort[] itemIds, ushort[] quantities);

    /// <summary>Locks the own offer at the revision the window showed (ADR-059).</summary>
    ValueTask<WorldMutationOutcome> SubmitTradeLockAsync(ulong connectionId, uint sessionId, uint revision);

    /// <summary>Takes the own lock back.</summary>
    ValueTask<WorldMutationOutcome> SubmitTradeUnlockAsync(ulong connectionId, uint sessionId);

    /// <summary>Confirms the locked trade at the revision the window showed.</summary>
    ValueTask<WorldMutationOutcome> SubmitTradeConfirmAsync(ulong connectionId, uint sessionId, uint revision);

    /// <summary>Cancels a trade or a request to trade.</summary>
    ValueTask<WorldMutationOutcome> SubmitTradeCancelAsync(ulong connectionId, uint sessionId);
}
