// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Items.Mail;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>The stacks attached to a letter, saved as an inventory blob, so they keep every property.</summary>
internal static class MailItemsBlob
{
    public static byte[] Pack(ItemSlot[] items)
    {
        InventoryContainer container = new(MailLimits.MaxItems);
        for (int i = 0; i < items.Length; i++)
        {
            container.SetSlot(i, items[i]);
        }

        return InventoryBinaryCodec.Serialize(container);
    }

    public static ItemSlot[] Unpack(byte[] blob, long mailId)
    {
        InventoryContainer container = new(MailLimits.MaxItems);
        if (!InventoryBinaryCodec.TryDeserializeInto(blob, container))
        {
            // Never read a damaged letter as empty: that would lose the goods on the next claim.
            throw new System.IO.InvalidDataException($"The items of letter {mailId.ToString(CultureInfo.InvariantCulture)} cannot be read.");
        }

        List<ItemSlot> items = new(MailLimits.MaxItems);
        ReadOnlySpan<ItemSlot> slots = container.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty)
            {
                items.Add(slots[i]);
            }
        }

        return [.. items];
    }
}
