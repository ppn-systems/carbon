// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Social;

namespace Carbon.Abstractions.World;

/// <summary>
/// The world half of a guild vault operation (ADR-085): both steps run on the tick. Between them the character's saves are
/// held, so nothing but the vault transaction writes it.
/// </summary>
public interface IGuildVaultWorld
{
    /// <summary>Checks the request, applies what leaves the player, holds their saves and builds the record to commit.</summary>
    /// <param name="ticket">The operation; <see cref="GuildVaultTicket.Result"/> says what happened.</param>
    /// <returns>A task that completes once a tick has run it.</returns>
    ValueTask PrepareVaultAsync(GuildVaultTicket ticket);

    /// <summary>Releases the hold: gives the player what the commit moved to them, or returns what did not move.</summary>
    /// <param name="ticket">A ticket whose prepare answered <c>Ok</c> (not an open).</param>
    /// <param name="committed">Whether the transaction committed.</param>
    /// <returns>A task that completes once a tick has run it.</returns>
    ValueTask CompleteVaultAsync(GuildVaultTicket ticket, bool committed);
}
