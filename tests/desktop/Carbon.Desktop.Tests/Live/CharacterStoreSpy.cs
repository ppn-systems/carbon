// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Desktop.Tests.Live;

/// <summary>The live server's character store, remembering the last row saved and able to fail or hold a save.</summary>
internal sealed class CharacterStoreSpy(ICharacterStore inner) : ICharacterStore
{
    public CharacterRecord? LastSaved { get; private set; }

    /// <summary>Gets or sets whether every save throws.</summary>
    public bool Fails { get; set; }

    /// <summary>Gets or sets what every save waits for first.</summary>
    public Task Gate { get; set; } = Task.CompletedTask;

    public Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default) =>
        inner.ListByAccountAsync(accountId, ct);

    public Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default) => inner.FindByIdAsync(characterId, ct);

    public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default) => inner.ExistsByNameAsync(name, ct);

    public Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default) => inner.TryCreateAsync(character, ct);

    public async Task SaveBatchAsync(IReadOnlyList<CharacterRecord> characters, CancellationToken ct = default)
    {
        await this.Gate.ConfigureAwait(false);
        if (this.Fails)
        {
            throw new IOException("the disk is gone");
        }

        await inner.SaveBatchAsync(characters, ct).ConfigureAwait(false);
        if (characters.Count > 0)
        {
            this.LastSaved = characters[^1];
        }
    }
}
