// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using Carbon.Abstractions.Persistence;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Thread-safe cross-world handoff cache so zone transfers (e.g. Overworld &lt;-&gt; Cavern)
/// preserve Codex &amp; Wardrobe state immediately without waiting for async database flushes (ADR-079).
/// </summary>
public sealed class CodexTransferCache
{
    private readonly ConcurrentDictionary<Guid, CharacterCodexRecord> _records = new();

    /// <summary>Gets what was found while a codex could not be read, waiting to be added to the stored one.</summary>
    internal CodexUnsaved Unsaved { get; } = new();

    /// <summary>Stores the latest Codex snapshot for <see cref="CharacterCodexRecord.CharacterId"/>.</summary>
    public void Store(CharacterCodexRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        _records[record.CharacterId] = record;
    }

    /// <summary>Attempts to read the latest cached Codex snapshot for <paramref name="characterId"/>.</summary>
    public bool TryGet(Guid characterId, out CharacterCodexRecord? record) =>
        _records.TryGetValue(characterId, out record);
}
