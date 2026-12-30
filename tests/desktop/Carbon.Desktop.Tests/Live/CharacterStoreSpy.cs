// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data;

namespace Carbon.Desktop.Tests.Live;

/// <summary>The live server's character store, remembering the last row saved and able to fail or hold a save.</summary>
internal sealed class CharacterStoreSpy
{
    private readonly CarbonDatabase _db;

    public CharacterStoreSpy(CarbonDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _db.AsyncWriteGate = async (table, _, ct) =>
        {
            if (table == "characters")
            {
                await this.Gate.WaitAsync(ct).ConfigureAwait(false);
            }
        };
        _db.BeforeWriteHook = (table, _) =>
        {
            if (table == "characters" && this.Fails)
            {
                throw new IOException("the disk is gone");
            }
        };
        _db.Characters.AfterSaveBatchHook = batch =>
        {
            if (batch.Count > 0)
            {
                this.LastSaved = batch[^1];
            }
        };
    }

    public CharacterRecord? LastSaved { get; private set; }

    /// <summary>Gets or sets whether every save throws.</summary>
    public bool Fails { get; set; }

    /// <summary>Gets or sets what every save waits for first.</summary>
    public Task Gate { get; set; } = Task.CompletedTask;

    public Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default) =>
        _db.Characters.ListByAccountAsync(accountId, ct);

    public Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default) =>
        _db.Characters.FindByIdAsync(characterId, ct);

    public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default) =>
        _db.Characters.ExistsByNameAsync(name, ct);

    public Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default) =>
        _db.Characters.TryCreateAsync(character, ct);

    public Task SaveBatchAsync(List<CharacterRecord> characters, CancellationToken ct = default) =>
        _db.Characters.SaveBatchAsync(characters, ct);
}
