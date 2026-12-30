// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Carbon.Abstractions.Persistence;

namespace Carbon.Host.Tests;

/// <summary>A character store that writes down whose record it was given.</summary>
internal sealed class SavedBags : IDisposable
{
    private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();
    private readonly Lock _gate = new();
    private readonly List<CharacterRecord> _records = [];

    public SavedBags()
    {
        _db.Characters.AfterSaveBatchHook = batch =>
        {
            lock (_gate)
            {
                _records.AddRange(batch);
            }
        };
    }

    public CharacterStore Store => _db.Characters;

    public void Dispose() => _db.Dispose();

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
