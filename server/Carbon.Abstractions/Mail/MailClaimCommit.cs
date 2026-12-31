// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence.Identity;

namespace Carbon.Abstractions.Mail;

/// <summary>A letter emptied, saved with the character who collects it in one transaction (ADR-110 D6).</summary>
/// <param name="OperationId">Unique id; tells a lost commit answer apart from a failed commit.</param>
/// <param name="Claimer">The character after the step, holding what the letter held.</param>
/// <param name="MailId">The letter claimed.</param>
/// <param name="NowUnixMs">Time of the step.</param>
public sealed record MailClaimCommit(Guid OperationId, CharacterRecord Claimer, long MailId, long NowUnixMs);
