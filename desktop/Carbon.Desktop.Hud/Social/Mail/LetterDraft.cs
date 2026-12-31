// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Items.Mail;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>The letter as the write page holds it, made into what is sent; the server checks everything.</summary>
internal static class LetterDraft
{
    /// <summary>Gets the gold typed in the letter, 0 for an empty or unreadable box.</summary>
    public static long Gold(MailViewState view) => long.TryParse(view.Gold.Text, NumberStyles.None, CultureInfo.InvariantCulture, out long typed) ? typed : 0L;

    /// <summary>Gets the letter to send: the recipient, the words, the gold and what the attached bag places hold now.</summary>
    public static MailDraft Of(MailViewState view, IWorldInventoryView inventory)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(inventory);
        Span<ushort> slots = stackalloc ushort[MailLimits.MaxItems];
        Span<ushort> ids = stackalloc ushort[MailLimits.MaxItems];
        Span<int> quantities = stackalloc int[MailLimits.MaxItems];
        int count = 0;
        for (int i = 0; i < view.Attached.Length; i++)
        {
            int slot = view.Attached[i];
            ItemSlot item = slot < 0 ? ItemSlot.Empty : BagSlots.Read(inventory, slot);
            if (!item.IsEmpty)
            {
                (slots[count], ids[count], quantities[count]) = ((ushort)slot, (ushort)item.ItemId, item.Quantity);
                count++;
            }
        }

        return new MailDraft(
            view.Recipient.Text.Trim(), view.Message.Text, Gold(view), slots[..count].ToArray(), ids[..count].ToArray(), quantities[..count].ToArray());
    }
}
