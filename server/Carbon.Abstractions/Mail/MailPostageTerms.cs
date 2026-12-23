// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Mail;

/// <summary>The postage terms the client shows (ADR-110 D3).</summary>
/// <param name="Postage">Postage of a letter.</param>
/// <param name="PostagePerItem">Extra postage of each stack.</param>
/// <param name="GoldPercent">Extra postage in percent of the attached gold.</param>
/// <param name="MaxGold">Most gold one letter carries.</param>
public sealed record MailPostageTerms(long Postage, long PostagePerItem, byte GoldPercent, long MaxGold);
