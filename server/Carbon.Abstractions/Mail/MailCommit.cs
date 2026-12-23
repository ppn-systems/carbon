// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items;

namespace Carbon.Abstractions.Mail;

/// <summary>A send or a claim, saved with the character in one transaction (ADR-110 D6).</summary>
/// <param name="OperationId">Unique id; tells a lost commit answer apart from a failed commit.</param>
/// <param name="Kind">Send or Claim.</param>
/// <param name="Character">The acting character after the step.</param>
/// <param name="Mail">The new letter of a send, or the letter claimed.</param>
/// <param name="ActorId">The acting character.</param>
/// <param name="SendsPerDay">For a send: letters the actor may send a day.</param>
/// <param name="InboxSize">For a send: letters the recipient's inbox holds.</param>
/// <param name="NowUnixMs">Time of the step.</param>
public sealed record MailCommit(
    Guid OperationId,
    MailRequestKind Kind,
    CharacterRecord Character,
    MailRecord Mail,
    Guid ActorId,
    int SendsPerDay,
    int InboxSize,
    long NowUnixMs);
