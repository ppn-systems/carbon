// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Mail;

/// <summary>What the open mail window shows.</summary>
/// <param name="Page">Page of the inbox, from 0.</param>
/// <param name="Total">Letters in the inbox.</param>
/// <param name="Letters">The page, newest first.</param>
/// <param name="Postage">Postage of a letter.</param>
/// <param name="PostagePerItem">Extra postage of each stack.</param>
/// <param name="GoldPercent">Extra postage in percent of the attached gold.</param>
/// <param name="MaxGold">Most gold one letter carries.</param>
public sealed record MailContents(
    int Page, int Total, IReadOnlyList<MailEntry> Letters, long Postage, long PostagePerItem, byte GoldPercent, long MaxGold);
