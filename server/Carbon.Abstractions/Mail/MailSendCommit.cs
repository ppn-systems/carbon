// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence.Identity;

namespace Carbon.Abstractions.Mail;

/// <summary>A new letter, saved with its sender in one transaction (ADR-110 D6).</summary>
/// <param name="OperationId">Unique id; tells a lost commit answer apart from a failed commit.</param>
/// <param name="Sender">The sender after the step.</param>
/// <param name="Mail">The new letter.</param>
/// <param name="SendsPerDay">Letters the sender may send a day.</param>
/// <param name="InboxSize">Letters the recipient's inbox holds.</param>
/// <param name="NowUnixMs">Time of the step.</param>
public sealed record MailSendCommit(
    Guid OperationId, CharacterRecord Sender, MailRecord Mail, int SendsPerDay, int InboxSize, long NowUnixMs);
