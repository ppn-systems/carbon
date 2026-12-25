// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Commerce;
using Carbon.Economy.Trading;
using Carbon.Infrastructure.Persistence.InMemory;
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

    [Fact]
    public async Task SaveAsync_AFailedSavePutBack_ComesAgainWithTheNextTake()
    {
        TraderBook book = new(TestGameplayEntropy.Key(1UL));
        FailOnceStore store = new();
        TraderSalesLedger ledger = new(book, store);
        ledger.ImportLocked([TraderSalesCodec.Encode(new TraderSalesRecord(5UL, 3L, [2]))]);
        ledger.TakeChangedLocked().Should().BeEmpty("what was read back is not changed");
        book.MarkDirty(5UL);
        List<TraderSalesRecord> first = ledger.TakeChangedLocked();

        await FluentActions.Awaiting(() => ledger.SaveAsync(first)).Should().ThrowAsync<IOException>();
        ledger.TakeChangedLocked().Should().BeEmpty();
        ledger.PutBackLocked(first);
        List<TraderSalesRecord> again = ledger.TakeChangedLocked();
        await ledger.SaveAsync(again);

        again.Should().BeEquivalentTo(first);
        IReadOnlyList<TraderStockRecord> saved = await ledger.ReadAsync();
        saved.Should().ContainSingle().Which.Sold.Should().Equal(2, 0, 0, 0);
    }

    [Fact]
    public async Task SaveAsync_NothingChanged_DoesNotCallTheStore()
    {
        FailOnceStore store = new();

        await new TraderSalesLedger(new TraderBook(TestGameplayEntropy.Key(1UL)), store).SaveAsync([]);

        store.Saves.Should().Be(0);
    }

    private sealed class FailOnceStore : ITraderStockStore
    {
        private readonly InMemoryTraderStockStore _inner = new();

        public int Saves { get; private set; }

        public Task<IReadOnlyList<TraderStockRecord>> LoadAllAsync(CancellationToken ct = default) => _inner.LoadAllAsync(ct);

        public Task SaveBatchAsync(IReadOnlyList<TraderStockRecord> sales, CancellationToken ct = default) =>
            this.Saves++ == 0 ? Task.FromException(new IOException("unreachable")) : _inner.SaveBatchAsync(sales, ct);
    }
}
