// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Lifecycle;

/// <summary>
/// The world half of a step that is prepared, committed outside the world and then finished (ADR-085 D5, ADR-086 D7,
/// ADR-110 D6): both calls run on the tick. Between them the character's saves are held, so nothing but the commit writes it.
/// </summary>
/// <typeparam name="TTicket">What the two halves hand each other.</typeparam>
public interface IPreparedStepWorld<TTicket>
    where TTicket : class, IPreparedTicket<TTicket>
{
    /// <summary>Identifies the sender, checks the request, applies what leaves them and builds the record to commit.</summary>
    ValueTask PrepareAsync(TTicket ticket);

    /// <summary>Releases the hold: gives the player what the commit moved to them, or returns what did not move.</summary>
    ValueTask CompleteAsync(TTicket ticket, bool committed);
}
