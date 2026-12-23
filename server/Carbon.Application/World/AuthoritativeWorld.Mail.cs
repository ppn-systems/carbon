// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.World;
using Carbon.Economy.Config;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World;

// Mail (ADR-110): the rules live in MailWorldService.
public sealed partial class AuthoritativeWorld : IMailWorld
{
    /// <summary>Gets the mail terms of the active economy.</summary>
    public MailConfig MailTerms => _economy?.Config.Mail ?? new MailConfig();

    /// <inheritdoc/>
    public ValueTask PrepareMailAsync(MailTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _mail.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteMailAsync(MailTicket ticket, bool committed) => _mail.CompleteAsync(ticket, committed);

    private bool IsNearMailboxLocked(Vector2 position) => StationReach.IsNearStructure(
        _chunkWorld.Buildings, position, _chunkWorld.TileSize, StructureKind.Mailbox, StructureKind.Mailbox, StationReach.MailboxTiles);
}
