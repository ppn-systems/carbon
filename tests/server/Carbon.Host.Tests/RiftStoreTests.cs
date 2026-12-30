// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The durable half of the rift's level and daily limits (ADR-106 D9).</summary>
public sealed class RiftStoreTests
{
    [Fact]
    public async Task Store_KeepsProgressOverAReopen_AndNeverGoesBackwards()
    {
        Guid id = Guid.NewGuid();
        using TestDatabase database = TestDatabase.Create();
        RiftStore store = database.Database.Rift;
        (await store.LoadAsync(id).ConfigureAwait(true)).Should().Be(default(RiftProgressRecord));
        await store.SaveAsync(id, new RiftProgressRecord(4, 100, 5)).ConfigureAwait(true);
        await store.SaveAsync(id, new RiftProgressRecord(2, 100, 3)).ConfigureAwait(true);

        CarbonDatabase reopened = database.Reopen();
        RiftStore again = reopened.Rift;
        (await again.LoadAsync(id).ConfigureAwait(true)).Should().Be(new RiftProgressRecord(4, 100, 5));

        await again.SaveAsync(id, new RiftProgressRecord(5, 101, 1)).ConfigureAwait(true);
        (await again.LoadAsync(id).ConfigureAwait(true)).Should().Be(new RiftProgressRecord(5, 101, 1), "a new day starts its own count");
    }
}
