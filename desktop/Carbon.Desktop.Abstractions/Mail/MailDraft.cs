// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Mail;

/// <summary>A letter the player wrote.</summary>
/// <param name="Recipient">Character name.</param>
/// <param name="Text">Message.</param>
/// <param name="Gold">Gold attached.</param>
/// <param name="BagSlots">Bag slot of each attached stack.</param>
/// <param name="ItemIds">Item seen in each slot.</param>
/// <param name="Quantities">Quantity seen in each slot.</param>
public sealed record MailDraft(
    string Recipient, string Text, long Gold, IReadOnlyList<ushort> BagSlots, IReadOnlyList<ushort> ItemIds, IReadOnlyList<int> Quantities);
