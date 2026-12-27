// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Economy.Handover;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// What a feature says about its own handovers (ADR-182 D2): who asks, its checks, and what changes hands. Holding,
/// recording, telling and giving back are not its business. Called under the world lock.
/// </summary>
/// <typeparam name="TTicket">The operation passed between the two sides.</typeparam>
internal interface IHandoverFeature<TTicket>
    where TTicket : class
{
    WorldCommandKind KindOf(TTicket ticket);

    /// <summary>Gets the player whose goods would move, or null once the answer is on the ticket.</summary>
    PlayerState? Meet(TTicket ticket);

    /// <summary>Gets what changes hands, or null when the feature's own checks refused it.</summary>
    GoodsHandover? Offer(TTicket ticket, PlayerState state);

    /// <summary>Answers that the bag or the purse cannot make the handover.</summary>
    void Refuse(TTicket ticket, HandoverRefusal why);

    /// <summary>Answers that the goods are held.</summary>
    void Accept(TTicket ticket);

    /// <summary>Answers that the request cannot be served now.</summary>
    void Unavailable(TTicket ticket);
}
