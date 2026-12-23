// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="IGuildVaultStore"/> (tests). The character goes to the given store first.</summary>
public sealed class InMemoryGuildVaultStore : IGuildVaultStore
{
    private readonly ICharacterStore? _characters;
    private readonly Dictionary<Guid, GuildVaultRecord> _vaults = [];
    private readonly Dictionary<Guid, List<GuildVaultLogEntry>> _logs = [];
    private readonly HashSet<Guid> _operations = [];
    private readonly Lock _gate = new();

    /// <summary>Initializes a new instance of the <see cref="InMemoryGuildVaultStore"/> class.</summary>
    /// <param name="characters">Where the acting character is saved, when the test keeps one.</param>
    public InMemoryGuildVaultStore(ICharacterStore? characters = null) => _characters = characters;

    /// <inheritdoc/>
    public Task<GuildVaultRecord> LoadAsync(Guid guildId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_vaults.TryGetValue(guildId, out GuildVaultRecord? vault) ? vault : new GuildVaultRecord(1, 0L, []));
        }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<GuildVaultLogEntry>> LoadLogAsync(Guid guildId, int limit, CancellationToken ct = default)
    {
        lock (_gate)
        {
            List<GuildVaultLogEntry> lines = [];
            if (_logs.TryGetValue(guildId, out List<GuildVaultLogEntry>? log))
            {
                for (int i = log.Count - 1; i >= 0 && lines.Count < limit; i--)
                {
                    lines.Add(log[i]);
                }
            }

            return Task.FromResult<IReadOnlyList<GuildVaultLogEntry>>(lines);
        }
    }

    /// <inheritdoc/>
    public Task<int> CountWithdrawalsAsync(Guid guildId, Guid characterId, long sinceUnixMs, CancellationToken ct = default)
    {
        lock (_gate)
        {
            int count = 0;
            if (_logs.TryGetValue(guildId, out List<GuildVaultLogEntry>? log))
            {
                foreach (GuildVaultLogEntry line in log)
                {
                    if (line.CharacterId == characterId && line.Kind == GuildVaultLogKind.Withdraw && line.AtUnixMs >= sinceUnixMs)
                    {
                        count++;
                    }
                }
            }

            return Task.FromResult(count);
        }
    }

    /// <inheritdoc/>
    public async Task<bool> HasItemsAsync(Guid guildId, CancellationToken ct = default) =>
        (await this.LoadAsync(guildId, ct).ConfigureAwait(false)).Slots.Count > 0;

    /// <inheritdoc/>
    public async Task CommitAsync(GuildVaultCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        if (_characters is not null)
        {
            await _characters.SaveBatchAsync([commit.Character], ct).ConfigureAwait(false);
        }

        lock (_gate)
        {
            SortedDictionary<byte, GuildVaultSlotRecord> slots = [];
            if (_vaults.TryGetValue(commit.GuildId, out GuildVaultRecord? vault))
            {
                foreach (GuildVaultSlotRecord slot in vault.Slots)
                {
                    slots[slot.Slot] = slot;
                }
            }

            foreach (GuildVaultSlotRecord slot in commit.Slots)
            {
                if (slot.Item.IsEmpty)
                {
                    _ = slots.Remove(slot.Slot);
                }
                else
                {
                    slots[slot.Slot] = slot;
                }
            }

            _vaults[commit.GuildId] = new GuildVaultRecord(commit.Level, commit.Donated, [.. slots.Values]);
            if (!_logs.TryGetValue(commit.GuildId, out List<GuildVaultLogEntry>? log))
            {
                log = _logs[commit.GuildId] = [];
            }

            log.Add(commit.Entry);
            _ = _operations.Add(commit.OperationId);
        }
    }

    /// <inheritdoc/>
    public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_operations.Contains(operationId));
        }
    }
}
