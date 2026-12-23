// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Mail;

/// <summary>One bag stack the sender attaches, as they saw it.</summary>
/// <param name="BagSlot">Bag slot.</param>
/// <param name="ItemId">Item seen there.</param>
/// <param name="Quantity">Quantity seen there.</param>
public readonly record struct MailLine(int BagSlot, ushort ItemId, int Quantity);
