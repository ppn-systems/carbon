// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Carbon.Abstractions.Persistence;
using NSubstitute;

namespace Carbon.Host.Tests;

/// <summary>A character store that writes down whose record it was given.</summary>
internal sealed class SavedBags
{
    private readonly Lock _gate = new();
    private readonly List<CharacterRecord> _records = [];

    public SavedBags()
    {
        this.Store = Substitute.For<ICharacterStore>();
        _ = this.Store.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                lock (_gate)
                {
                    _records.AddRange(call.Arg<IReadOnlyList<CharacterRecord>>());
                }

                return System.Threading.Tasks.Task.CompletedTask;
            });
    }

    public ICharacterStore Store { get; }

    public void Clear()
    {
        lock (_gate)
        {
            _records.Clear();
        }
    }

    public int CountOf(Guid characterId)
    {
        lock (_gate)
        {
            return _records.Count(r => r.Id == characterId);
        }
    }
}
