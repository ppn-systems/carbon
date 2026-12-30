// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.Abstractions.Persistence;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>A character store that writes every saved batch into the transcript, and can refuse the next one.</summary>
internal sealed class ScriptCharacterStore : IDisposable
{
    private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();
    private bool _refuse;

    public ScriptCharacterStore(TranscriptSink text)
    {
        _db.BeforeWriteHook = (table, _) =>
        {
            if ((table == "characters" || table == "world_rows") && _refuse)
            {
                _refuse = false;
                text.Note("store refused", 1);
                throw new IOException("the store is down");
            }
        };
        _db.Characters.AfterSaveBatchHook = batch =>
        {
            foreach (CharacterRecord record in batch.OrderBy(r => r.Name, StringComparer.Ordinal))
            {
                text.Note("stored", record with { UpdatedAtUtc = default });
            }
        };
        _db.WorldRows.AfterCommitHook = commit =>
        {
            foreach (CharacterRecord record in commit.Characters.OrderBy(r => r.Name, StringComparer.Ordinal))
            {
                text.Note("stored", record with { UpdatedAtUtc = default });
            }
        };
    }

    public CharacterStore Store => _db.Characters;

    public WorldRowsStore WorldRows => _db.WorldRows;

    public void RefuseNext() => _refuse = true;

    public void Dispose() => _db.Dispose();
}
