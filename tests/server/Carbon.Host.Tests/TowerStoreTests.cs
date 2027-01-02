// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The tower progress table and store (ADR-225 D4, D5 and D8).</summary>
public sealed class TowerStoreTests
{
    private static readonly Func<Guid, int, TowerProgressRecord> s_pay =
        static (_, floor) => new TowerProgressRecord(0, floor, [new TowerHolding(7, 1), new TowerHolding((uint)floor, 2)]);

    [Fact]
    public async Task Pass_PaysEveryNewFloorOnce_AlsoAfterTheStoreIsOpenedAgain()
    {
        using TestDatabase database = TestDatabase.Create();
        Guid character = Guid.NewGuid();
        {
            TowerStore store = database.Open().Tower;
            (await store.LoadAsync(character).ConfigureAwait(true)).Should().Be(default(TowerProgressRecord));
            IReadOnlyList<TowerPaidFloor> first = await store.PassAsync(character, 3, s_pay).ConfigureAwait(true);
            first.Select(paid => paid.Floor).Should().Equal(1, 2, 3);
            (await store.PassAsync(character, 3, s_pay).ConfigureAwait(true)).Should().BeEmpty("the same floor again, after a lost answer");
            (await store.PassAsync(character, 2, s_pay).ConfigureAwait(true)).Should().BeEmpty();
        }

        CarbonDatabase again = database.Reopen();
        (await again.Tower.PassAsync(character, 3, s_pay).ConfigureAwait(true)).Should().BeEmpty("the server restarted");
        TowerProgressRecord row = await again.Tower.LoadAsync(character).ConfigureAwait(true);
        row.HighestFloor.Should().Be(3);
        row.WaitingGold.Should().Be(6L);
        row.WaitingItems.Should().BeEquivalentTo([new TowerHolding(7, 3), new TowerHolding(1, 2), new TowerHolding(2, 2), new TowerHolding(3, 2)]);
    }

    [Fact]
    public async Task Waiting_IsTakenByOneCallerOnly_AndComesBackWhenHeld()
    {
        using TestDatabase database = TestDatabase.Create();
        TowerStore store = database.Open().Tower;
        Guid character = Guid.NewGuid();
        _ = await store.PassAsync(character, 2, s_pay).ConfigureAwait(true);

        TowerProgressRecord[] both = await Task.WhenAll(store.TakeWaitingAsync(character), store.TakeWaitingAsync(character)).ConfigureAwait(true);

        both.Should().ContainSingle(taken => taken.HasWaiting);
        TowerProgressRecord taken = both.Single(t => t.HasWaiting);
        taken.WaitingGold.Should().Be(3L);
        await store.HoldAsync(character, new TowerProgressRecord(0, 1L, [new TowerHolding(7, 1)])).ConfigureAwait(true);
        TowerProgressRecord row = await store.LoadAsync(character).ConfigureAwait(true);
        row.Should().Match<TowerProgressRecord>(r => r.HighestFloor == 2 && r.WaitingGold == 1L);
        row.WaitingItems.Should().Equal(new TowerHolding(7, 1));
    }

    [Fact]
    public async Task Taking_NeverTakesMoreThanAsked()
    {
        using TestDatabase database = TestDatabase.Create();
        TowerStore store = database.Open().Tower;
        Guid character = Guid.NewGuid();
        _ = await store.PassAsync(character, 2, s_pay).ConfigureAwait(true);

        TowerProgressRecord taken = await store.TakeWaitingAsync(character, new TowerProgressRecord(0, 2L, [new TowerHolding(7, 1)])).ConfigureAwait(true);

        taken.WaitingGold.Should().Be(2L);
        taken.WaitingItems.Should().Equal(new TowerHolding(7, 1));
        (await store.LoadAsync(character).ConfigureAwait(true)).WaitingGold.Should().Be(1L);
    }
}
