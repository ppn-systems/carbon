// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Mail;

namespace Carbon.Abstractions.World;

/// <summary>
/// The world half of a mail step (ADR-110 D6): both calls run on the tick. Between them the character's saves are held,
/// so nothing but the mail transaction writes it.
/// </summary>
public interface IMailWorld
{
    /// <summary>Identifies the actor, checks the request, applies what leaves them and builds the record to commit.</summary>
    ValueTask PrepareMailAsync(MailTicket ticket);

    /// <summary>Releases the hold: gives the player what the commit moved to them, or returns what did not move.</summary>
    ValueTask CompleteMailAsync(MailTicket ticket, bool committed);
}
