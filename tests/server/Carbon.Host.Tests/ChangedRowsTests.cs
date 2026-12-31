// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Core.Persistence;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The save loop that rift and tower progress share.</summary>
public sealed class ChangedRowsTests
{
    private readonly List<int> _stored = [];
    private readonly List<Exception> _failures = [];
    private readonly ChangedRows<int> _rows = new(new Lock());
    private readonly Guid _id = Guid.NewGuid();

    [Fact]
    public async Task SaveAsync_RowChangedMeanwhile_IsStoredAgain()
    {
        _rows.Set(_id, 1);

        await this.SaveAsync(row => _rows.Set(_id, row + 1));
        await this.SaveAsync();
        await this.SaveAsync();

        _stored.Should().Equal(1, 2);
        _rows.TryGet(_id, out _).Should().BeFalse();
    }

    [Fact]
    public async Task SaveAsync_FailedRow_StaysForTheNextCall()
    {
        _rows.Set(_id, 3);

        await this.SaveAsync(_ => throw new InvalidOperationException("down"));
        _rows.TryGet(_id, out int waiting).Should().BeTrue();
        await this.SaveAsync();

        waiting.Should().Be(3);
        _failures.Should().ContainSingle();
        _stored.Should().Equal(3);
        _rows.TryGet(_id, out _).Should().BeFalse();
    }

    private Task SaveAsync(Action<int>? meanwhile = null) => _rows.SaveAsync(
        (_, row, _) =>
        {
            meanwhile?.Invoke(row);
            _stored.Add(row);
            return Task.CompletedTask;
        },
        _failures.Add,
        CancellationToken.None);
}
