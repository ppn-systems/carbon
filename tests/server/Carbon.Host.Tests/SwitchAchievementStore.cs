// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.InMemory;

namespace Carbon.Host.Tests;

/// <summary>An in-memory achievement store that can be made to fail or to wait.</summary>
internal sealed class SwitchAchievementStore : IAchievementStore
{
    public InMemoryAchievementStore Inner { get; } = new();

    public bool LoadFails { get; set; }

    public bool SaveFails { get; set; }

    public TaskCompletionSource? LoadGate { get; set; }

    public TaskCompletionSource? SaveGate { get; set; }

    public int Loads { get; private set; }

    public async Task<CharacterAchievementRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        this.Loads++;
        if (this.LoadGate is { } gate)
        {
            await gate.Task.ConfigureAwait(false);
        }

        return this.LoadFails ? throw new IOException("down") : await this.Inner.LoadAsync(characterId, ct).ConfigureAwait(false);
    }

    public async Task UpsertAsync(CharacterAchievementRecord record, CancellationToken ct = default)
    {
        if (this.SaveGate is { } gate)
        {
            await gate.Task.ConfigureAwait(false);
        }

        if (this.SaveFails)
        {
            throw new IOException("down");
        }

        await this.Inner.UpsertAsync(record, ct).ConfigureAwait(false);
    }
}
