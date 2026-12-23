// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Social;
using Carbon.Progression.Achievements;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Achievements;

/// <summary>Loading and write-behind saving of the ledger.</summary>
public sealed partial class AchievementLedger
{
    private readonly List<CharacterAchievementRecord> _saving = [];

    /// <summary>Waits for every load that has started (tests, shutdown).</summary>
    public Task WaitForLoadsAsync()
    {
        lock (_gate)
        {
            return Task.WhenAll(_loads);
        }
    }

    /// <summary>Saves every changed character, retries failed loads and forgets saved characters who left.</summary>
    public async Task FlushAsync(CancellationToken ct = default)
    {
        List<AchievementEntry> unloaded = [];
        lock (_gate)
        {
            foreach (AchievementEntry entry in _entries.Values)
            {
                if (!entry.IsLoaded)
                {
                    unloaded.Add(entry);
                }
            }
        }

        foreach (AchievementEntry entry in unloaded)
        {
            this.StartLoad(entry);
        }

        await this.WaitForLoadsAsync().ConfigureAwait(false);
        lock (_gate)
        {
            _ = _loads.RemoveAll(static t => t.IsCompleted);
            _saving.Clear();
            foreach (AchievementEntry entry in _entries.Values)
            {
                if (entry.IsLoaded && entry.IsDirty)
                {
                    _saving.Add(this.ToRecordLocked(entry));
                    entry.IsDirty = false;
                }
            }
        }

        foreach (CharacterAchievementRecord record in _saving.ToArray())
        {
            if (_store is null)
            {
                break;
            }

            try
            {
                await _store.UpsertAsync(record, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                lock (_gate)
                {
                    this.EntryLocked(record.CharacterId).IsDirty = true;
                }

                _logger?.LogWarning(ex, "Failed to persist achievements for character {CharacterId}", record.CharacterId);
            }
        }

        // Without a store the entries are the only copy.
        if (_store is null)
        {
            return;
        }

        lock (_gate)
        {
            List<Guid> gone = [];
            foreach (AchievementEntry entry in _entries.Values)
            {
                if (entry.ConnectionId == 0UL && entry.IsLoaded && !entry.IsDirty)
                {
                    gone.Add(entry.CharacterId);
                }
            }

            foreach (Guid id in gone)
            {
                _ = _entries.Remove(id);
            }
        }
    }

    private void StartLoad(AchievementEntry entry)
    {
        lock (_gate)
        {
            if (entry.IsLoaded || entry.IsLoading)
            {
                return;
            }

            entry.IsLoading = true;
        }

        Task load = this.LoadAsync(entry);
        lock (_gate)
        {
            if (!load.IsCompleted)
            {
                _loads.Add(load);
            }
        }
    }

    private async Task LoadAsync(AchievementEntry entry)
    {
        try
        {
            CharacterAchievementRecord? record = _store is null
                ? null
                : await _store.LoadAsync(entry.CharacterId).ConfigureAwait(false);
            uint[]? history = record is null && _history is not null
                ? await _history.ReadAsync(entry.CharacterId).ConfigureAwait(false)
                : null;
            this.CompleteLoad(entry, record, history);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Nothing is saved for an unloaded entry, so the stored progress is never overwritten; a later flush retries.
            lock (_gate)
            {
                entry.IsLoading = false;
            }

            _logger?.LogWarning(ex, "Failed to load achievements for character {CharacterId}", entry.CharacterId);
        }
    }

    private void CompleteLoad(AchievementEntry entry, CharacterAchievementRecord? record, uint[]? history)
    {
        List<AchievementDefinition> earned = [];
        uint[] counters;
        string[] ids;
        string title;
        ulong connectionId;
        ulong[] others = [];
        lock (_gate)
        {
            uint[] live = [.. entry.Counters];
            Array.Clear(entry.Counters);
            if (record is not null)
            {
                this.ReadRecordLocked(entry, record);
            }

            for (int i = 0; i < entry.Counters.Length; i++)
            {
                // History was earned before this session: Creative Mode must not drop it, because it is read only once.
                uint held = Math.Max(entry.IsCreative ? 0U : entry.Seeds[i], history is not null && i < history.Length ? history[i] : 0U);
                if (held > entry.Counters[i])
                {
                    entry.Counters[i] = held;
                    entry.IsDirty = true;
                }
            }

            // What the character already had is earned without a notice; what happened since is announced.
            for (int i = 0; i < entry.Counters.Length; i++)
            {
                _ = this.EarnLocked(entry, (AchievementCounter)i, notify: false);
            }

            for (int i = 0; i < live.Length; i++)
            {
                AchievementCounter counter = (AchievementCounter)i;
                if (live[i] > 0U && ApplyLocked(entry, counter, live[i], sum: !IsBestValue(counter)) &&
                    this.EarnLocked(entry, counter, notify: true) is { } fired)
                {
                    earned.AddRange(fired);
                }
            }

            if (entry.TitleId.Length > 0 && !this.HoldsLocked(entry, entry.TitleId))
            {
                entry.TitleId = string.Empty;
                entry.IsDirty = true;
            }

            entry.IsLoaded = true;
            entry.IsLoading = false;
            connectionId = entry.ConnectionId;
            title = entry.TitleId;
            (counters, ids) = this.SnapshotLocked(entry);
            if (connectionId != 0UL && title.Length > 0)
            {
                others = [.. _online.Keys];
            }
        }

        if (earned.Count > 0)
        {
            this.Announce(entry, earned);
        }
        else if (connectionId != 0UL)
        {
            _sink.SendAchievementStatus(connectionId, isReply: false, AchievementResult.Ok, title, counters, ids);
        }

        if (others.Length > 0)
        {
            _sink.SendPlayerTitles(others, replace: false, [entry.Name], [title]);
        }
    }

    private static bool IsBestValue(AchievementCounter counter) =>
        counter is AchievementCounter.PowerStage or AchievementCounter.TowerFloor or AchievementCounter.Friends or AchievementCounter.GuildJoined;

    private void ReadRecordLocked(AchievementEntry entry, CharacterAchievementRecord record)
    {
        foreach (string pair in record.Counters.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int at = pair.IndexOf('=', StringComparison.Ordinal);
            if (at > 0 &&
                Enum.TryParse(pair.AsSpan(0, at), out AchievementCounter counter) &&
                (int)counter < entry.Counters.Length &&
                uint.TryParse(pair.AsSpan(at + 1), NumberStyles.None, CultureInfo.InvariantCulture, out uint value))
            {
                entry.Counters[(int)counter] = value;
            }
        }

        foreach (string id in record.Earned.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int index = _catalog.IndexOf(id);
            if (index >= 0)
            {
                entry.Earned[index] = true;
            }
        }

        entry.TitleId = record.TitleId;
    }

    private CharacterAchievementRecord ToRecordLocked(AchievementEntry entry)
    {
        StringBuilder counters = new();
        for (int i = 0; i < entry.Counters.Length; i++)
        {
            if (entry.Counters[i] > 0U)
            {
                _ = counters.Append(CultureInfo.InvariantCulture, $"{(AchievementCounter)i}={entry.Counters[i]};");
            }
        }

        (_, string[] earned) = this.SnapshotLocked(entry);
        return new CharacterAchievementRecord(entry.CharacterId, counters.ToString(), string.Join(';', earned), entry.TitleId);
    }
}
