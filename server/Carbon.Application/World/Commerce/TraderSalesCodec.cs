// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using Carbon.Abstractions.Persistence.World;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Commerce;

/// <summary>A sales record as <c>trader_stock</c> keeps it: the units sold per stock slot, four little-endian bytes each.</summary>
internal static class TraderSalesCodec
{
    public static TraderStockRecord Encode(TraderSalesRecord record)
    {
        byte[] blob = new byte[record.Sold.Length * 4];
        for (int i = 0; i < record.Sold.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(i * 4), record.Sold[i]);
        }

        return new TraderStockRecord(unchecked((long)record.TraderKey), record.Epoch, blob);
    }

    public static TraderSalesRecord Decode(TraderStockRecord row)
    {
        int[] sold = new int[row.Sold.Length / 4];
        for (int i = 0; i < sold.Length; i++)
        {
            sold[i] = BinaryPrimitives.ReadInt32LittleEndian(row.Sold.AsSpan(i * 4));
        }

        return new TraderSalesRecord(unchecked((ulong)row.TraderKey), row.Epoch, sold);
    }
}
