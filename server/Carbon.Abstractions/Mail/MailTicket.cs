// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;
using Carbon.Items.Containers;
using Carbon.Abstractions.World;

namespace Carbon.Abstractions.Mail;

/// <summary>
/// One mail step between the mail side and the world (ADR-110 D6): the request, filled in by the world tick with who asks,
/// what moves and the character record to save with it.
/// </summary>
public sealed class MailTicket : IPreparedTicket<MailTicket>
{
    /// <summary>Gets the sender's connection.</summary>
    public required ulong ConnectionId { get; init; }

    /// <summary>Gets what to do; <see cref="MailRequestKind.Query"/> only identifies the sender.</summary>
    public required MailRequestKind Kind { get; init; }

    /// <summary>Gets whether the step needs a mailbox within reach.</summary>
    public bool AtMailbox { get; init; }

    /// <summary>Gets the stacks a send attaches.</summary>
    public IReadOnlyList<MailLine> Lines { get; init; } = [];

    /// <summary>Gets the gold a send attaches.</summary>
    public long Gold { get; init; }

    /// <summary>Gets the postage of a send.</summary>
    public long Postage { get; init; }

    /// <summary>Gets the other character: the recipient of a send, the sender of a claimed letter.</summary>
    public Guid Counterparty { get; init; }

    /// <summary>Gets the letter claimed.</summary>
    public MailRecord? Mail { get; init; }

    /// <summary>Gets or sets the outcome of the tick's checks.</summary>
    public MailResultCode Result { get; set; } = MailResultCode.Unavailable;

    /// <summary>Gets or sets the actor's character.</summary>
    public Guid CharacterId { get; set; }

    /// <summary>Gets or sets the actor's name.</summary>
    public string CharacterName { get; set; } = string.Empty;

    /// <summary>Gets or sets the stacks that move, in the order of <see cref="Lines"/> for a send.</summary>
    public ItemSlot[] Moved { get; set; } = [];

    /// <summary>Gets or sets the character as it must be saved with the step.</summary>
    public CharacterRecord? Character { get; set; }

    /// <summary>Gets or sets the older saves of this character that must finish before the commit.</summary>
    public Task PriorWrites { get; set; } = Task.CompletedTask;

    /// <summary>Gets or sets the save the world needs before it can prepare this request; nothing is held meanwhile.</summary>
    public Task? SaveFirst { get; set; }

    /// <summary>Gets or sets whether the character's saves are held for this step.</summary>
    public bool Held { get; set; }

    /// <summary>Gets or sets the world that prepared the step.</summary>
    public IPreparedStepWorld<MailTicket>? Origin { get; set; }
}
