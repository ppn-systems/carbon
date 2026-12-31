// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.World;
using Carbon.Application.World.Commerce;
using Carbon.Economy.Trading;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class TraderSalesLedgerTests
{
    [Fact]
    public void Codec_ARecord_IsFourLittleEndianBytesASlotThereAndBack()
    {
        TraderSalesRecord record = new(ulong.MaxValue - 1UL, 7L, [1, 0, 258]);

        TraderStockRecord row = TraderSalesCodec.Encode(record);

        row.TraderKey.Should().Be(-2L);
        row.Epoch.Should().Be(7L);
        row.Sold.Should().Equal(1, 0, 0, 0, 0, 0, 0, 0, 2, 1, 0, 0);
        TraderSalesCodec.Decode(row).Should().BeEquivalentTo(record);
    }
}
