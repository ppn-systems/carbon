// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Infrastructure.Persistence;
using Carbon.Abstractions.Persistence;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Migration <c>0037_tower_progress</c> and the tower store (ADR-095 D8).</summary>
public sealed class TowerStoreTests
{
    [Theory]
    [OnEachProvider]
    public async Task Progress_KeepsTheHighestFloor_AndAClaimIsTakenOncePerWeek(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = database.Open();
        await stores.Migrator.MigrateAsync().ConfigureAwait(true);
        ITowerStore store = stores.Tower;
        Guid character = Guid.NewGuid();

        (await store.LoadAsync(character).ConfigureAwait(true)).Should().Be(default(TowerProgressRecord));
        await store.SaveHighestFloorAsync(character, 12).ConfigureAwait(true);
        await store.SaveHighestFloorAsync(character, 3).ConfigureAwait(true);
        (await store.LoadAsync(character).ConfigureAwait(true)).HighestFloor.Should().Be(12);

        bool[] both = await Task.WhenAll(store.TryClaimAsync(character, 10, 1), store.TryClaimAsync(character, 10, 1)).ConfigureAwait(true);
        both.Count(claimed => claimed).Should().Be(1);
        (await store.TryClaimAsync(character, 10, 2).ConfigureAwait(true)).Should().BeTrue();
        (await store.LoadAsync(character).ConfigureAwait(true)).ClaimedIn(10).Should().Be(3);
        await store.ReleaseClaimAsync(character, 10, 1).ConfigureAwait(true);
        (await store.LoadAsync(character).ConfigureAwait(true)).ClaimedIn(10).Should().Be(2);
        (await store.TryClaimAsync(character, 11, 2).ConfigureAwait(true)).Should().BeTrue("a new week");
        (await store.LoadAsync(character).ConfigureAwait(true)).Should().Be(new TowerProgressRecord(12, 11, 2));
        (await store.TryClaimAsync(character, 10, 4).ConfigureAwait(true)).Should().BeFalse("the week only moves forward");
        (await store.LoadAsync(character).ConfigureAwait(true)).Should().Be(new TowerProgressRecord(12, 11, 2));
    }
}
