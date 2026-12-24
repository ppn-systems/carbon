// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using NSubstitute;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>A character store that writes every saved batch into the transcript, and can refuse the next one.</summary>
internal sealed class ScriptCharacterStore
{
    private bool _refuse;

    public ScriptCharacterStore(TranscriptSink text)
    {
        this.Store = Substitute.For<ICharacterStore>();
        _ = this.Store.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            IReadOnlyList<CharacterRecord> batch = call.Arg<IReadOnlyList<CharacterRecord>>();
            if (_refuse)
            {
                _refuse = false;
                text.Note("store refused", batch.Count);
                return Task.FromException(new IOException("the store is down"));
            }

            foreach (CharacterRecord record in batch.OrderBy(r => r.Name, StringComparer.Ordinal))
            {
                text.Note("stored", record with { UpdatedAtUtc = default });
            }

            return Task.CompletedTask;
        });
    }

    public ICharacterStore Store { get; }

    public void RefuseNext() => _refuse = true;
}
