// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Abstractions.Mail;

/// <summary>One letter of the inbox as the server pushed it (ADR-110).</summary>
/// <param name="Id">Letter id.</param>
/// <param name="Read">Whether it was opened.</param>
/// <param name="Returned">Whether it came back.</param>
/// <param name="Sender">Who wrote it; for a returned one, who did not collect it.</param>
/// <param name="Text">Message.</param>
/// <param name="Gold">Unclaimed gold.</param>
/// <param name="SecondsLeft">Seconds until it expires.</param>
/// <param name="Items">Unclaimed stacks.</param>
public sealed record MailEntry(ulong Id, bool Read, bool Returned, string Sender, string Text, long Gold, int SecondsLeft, IReadOnlyList<ItemSlot> Items)
{
    /// <summary>Gets whether something is left to collect.</summary>
    public bool HasContents => this.Gold > 0L || this.Items.Count > 0;
}
