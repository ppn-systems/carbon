// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Contracts.Social;
using Carbon.Progression.Achievements;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Achievements;

/// <summary>
/// Achievements and titles (ADR-108). One ledger serves every world, so progress follows a character across zones and
/// survives a leave until it is saved. Counting an event takes only the ledger's own gate and allocates nothing until
/// an achievement is earned. The gate is a leaf: nothing is sent and no other service is called while it is held.
/// </summary>
public sealed class AchievementLedger : IAchievementRecorder, IAchievementService, IPlayerPresenceObserver
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, AchievementEntry> _entries = [];
    private readonly Dictionary<ulong, AchievementEntry> _online = [];
    private readonly List<Task> _loads = [];
    private readonly List<CharacterAchievementRecord> _saving = [];
    private readonly AchievementCatalog _catalog;
    private readonly IAchievementStore? _store;
    private readonly IAchievementOutboundSink _sink;
    private readonly ISystemNoticeService _notices;
    private readonly IAchievementHistory? _history;
    private readonly Func<ulong, int> _stageOf;
    private readonly IGuildChannel? _guild;
    private readonly ILogger? _logger;

    /// <summary>Initializes a new instance of the <see cref="AchievementLedger"/> class.</summary>
    /// <param name="catalog">The achievements.</param>
    /// <param name="store">Saved progress, or <see langword="null"/> to keep it in memory only.</param>
    /// <param name="sink">Outbound packets.</param>
    /// <param name="notices">The earned lines.</param>
    /// <param name="stageOf">The character stage of a power value.</param>
    /// <param name="history">What existing characters had before achievements (ADR-108 D2).</param>
    /// <param name="guild">Who hears a rare achievement.</param>
    /// <param name="logger">Store failures.</param>
    public AchievementLedger(
        AchievementCatalog catalog,
        IAchievementStore? store,
        IAchievementOutboundSink sink,
        ISystemNoticeService notices,
        Func<ulong, int> stageOf,
        IAchievementHistory? history = null,
        IGuildChannel? guild = null,
        ILogger? logger = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _store = store;
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _notices = notices ?? throw new ArgumentNullException(nameof(notices));
        _stageOf = stageOf ?? throw new ArgumentNullException(nameof(stageOf));
        _history = history;
        _guild = guild;
        _logger = logger;
    }

    /// <inheritdoc/>
    public void Add(Guid characterId, AchievementCounter counter, uint amount = 1U) => this.Record(characterId, counter, amount, sum: true);

    /// <inheritdoc/>
    public void Reach(Guid characterId, AchievementCounter counter, uint value) => this.Record(characterId, counter, value, sum: false);

    /// <inheritdoc/>
    public void Seed(Guid characterId, AchievementCounter counter, uint value)
    {
        AchievementEntry entry;
        ulong connectionId = 0UL;
        string title = string.Empty;
        uint[] counters = [];
        string[] earned = [];
        lock (_gate)
        {
            entry = this.EntryLocked(characterId);
            if (entry.Tally.Hold(counter, value))
            {
                entry.IsDirty = true;
                connectionId = entry.ConnectionId;
                title = entry.Tally.Progress.TitleId;
                (counters, earned) = Snapshot(entry);
            }
        }

        if (connectionId != 0UL)
        {
            // What was already held is earned without a notice, but the player's tab still learns it.
            _sink.SendAchievementStatus(connectionId, isReply: false, AchievementResult.Ok, title, counters, earned);
        }

        this.StartLoad(entry);
    }

    /// <summary>Stops counting while a character plays in Creative Mode (ADR-108).</summary>
    public void SetCreative(Guid characterId, bool creative)
    {
        lock (_gate)
        {
            this.EntryLocked(characterId).Tally.IsCreative = creative;
        }
    }

    /// <inheritdoc/>
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255)
    {
        ArgumentException.ThrowIfNullOrEmpty(characterName);
        AchievementEntry entry;
        List<string> names = [];
        List<string> titles = [];
        ulong[] others = [];
        uint[]? counters = null;
        string[] earned = [];
        lock (_gate)
        {
            if (_online.TryGetValue(connectionId, out AchievementEntry? existing))
            {
                if (existing.CharacterId == characterId)
                {
                    return; // A zone change.
                }

                existing.ConnectionId = 0UL;
                _ = _online.Remove(connectionId);
            }

            entry = this.EntryLocked(characterId);
            _ = _online.Remove(entry.ConnectionId);
            entry.ConnectionId = connectionId;
            entry.Name = characterName;
            _online[connectionId] = entry;
            foreach (AchievementEntry online in _online.Values)
            {
                if (online.Tally.Progress.TitleId.Length > 0)
                {
                    names.Add(online.Name);
                    titles.Add(online.Tally.Progress.TitleId);
                }
            }

            if (entry.Tally.IsLoaded)
            {
                (counters, earned) = Snapshot(entry);
                if (entry.Tally.Progress.TitleId.Length > 0)
                {
                    others = this.OthersLocked(connectionId);
                }
            }
        }

        _sink.SendPlayerTitles([connectionId], replace: true, [.. names], [.. titles]);
        if (counters is not null)
        {
            _sink.SendAchievementStatus(connectionId, isReply: false, AchievementResult.Ok, entry.Tally.Progress.TitleId, counters, earned);
            if (others.Length > 0)
            {
                _sink.SendPlayerTitles(others, replace: false, [characterName], [entry.Tally.Progress.TitleId]);
            }
        }

        this.Seed(characterId, AchievementCounter.PowerStage, (uint)Math.Max(0, _stageOf(power)));
    }

    /// <inheritdoc/>
    public void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power) =>
        this.Reach(characterId, AchievementCounter.PowerStage, (uint)Math.Max(0, _stageOf(power)));

    /// <inheritdoc/>
    public void OnPlayerLeft(ulong connectionId)
    {
        lock (_gate)
        {
            if (_online.Remove(connectionId, out AchievementEntry? entry))
            {
                entry.ConnectionId = 0UL;
            }
        }
    }

    /// <inheritdoc/>
    public void Handle(ulong connectionId, AchievementAction action, string titleId)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        AchievementResult result = AchievementResult.Ok;
        uint[] counters;
        string[] earned;
        string title;
        string name = string.Empty;
        ulong[] everyone = [];
        AchievementEntry? entry;
        lock (_gate)
        {
            if (!_online.TryGetValue(connectionId, out entry))
            {
                return;
            }

            if (!entry.Tally.IsLoaded)
            {
                result = AchievementResult.NotReady;
            }
            else if (action == AchievementAction.SelectTitle)
            {
                if (!entry.Tally.TrySelectTitle(titleId, out bool changed))
                {
                    result = AchievementResult.NotEarned;
                }
                else if (changed)
                {
                    entry.IsDirty = true;
                    name = entry.Name;
                    everyone = [.. _online.Keys];
                }
            }

            (counters, earned) = Snapshot(entry);
            title = entry.Tally.Progress.TitleId;
        }

        _sink.SendAchievementStatus(connectionId, isReply: true, result, title, counters, earned);
        if (everyone.Length > 0)
        {
            _sink.SendPlayerTitles(everyone, replace: false, [name], [title]);
        }

        this.StartLoad(entry);
    }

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
                if (!entry.Tally.IsLoaded)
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
                if (entry.Tally.IsLoaded && entry.IsDirty)
                {
                    _saving.Add(AchievementRecordText.Write(entry.CharacterId, entry.Tally.Progress));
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
                if (entry.ConnectionId == 0UL && entry.Tally.IsLoaded && !entry.IsDirty)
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

    private void Record(Guid characterId, AchievementCounter counter, uint amount, bool sum)
    {
        AchievementEntry entry;
        List<AchievementDefinition>? earned;
        lock (_gate)
        {
            entry = this.EntryLocked(characterId);
            if (!entry.Tally.Counts(amount))
            {
                return;
            }

            entry.IsDirty |= entry.Tally.Count(counter, amount, sum, out earned);
        }

        if (earned is not null)
        {
            this.Announce(entry, earned);
        }

        this.StartLoad(entry);
    }

    private void StartLoad(AchievementEntry entry)
    {
        lock (_gate)
        {
            if (entry.Tally.IsLoaded || entry.IsLoading)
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
        AchievementProgress? saved = record is null ? null : AchievementRecordText.Read(_catalog, record);
        List<AchievementDefinition>? earned;
        uint[] counters;
        string[] ids;
        string title;
        ulong connectionId;
        ulong[] others = [];
        lock (_gate)
        {
            earned = entry.Tally.Load(saved, history, out bool changed);
            entry.IsDirty |= changed;
            entry.IsLoading = false;
            connectionId = entry.ConnectionId;
            title = entry.Tally.Progress.TitleId;
            (counters, ids) = Snapshot(entry);
            if (connectionId != 0UL && title.Length > 0)
            {
                others = [.. _online.Keys];
            }
        }

        if (earned is not null)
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

    private void Announce(AchievementEntry entry, List<AchievementDefinition> earned)
    {
        ulong connectionId;
        string name;
        uint[] counters;
        string[] ids;
        string title;
        lock (_gate)
        {
            connectionId = entry.ConnectionId;
            name = entry.Name;
            title = entry.Tally.Progress.TitleId;
            (counters, ids) = Snapshot(entry);
        }

        if (connectionId == 0UL)
        {
            return;
        }

        List<ulong> guild = [];
        for (int i = 0; i < earned.Count; i++)
        {
            _notices.Notify(connectionId, SystemNoticeKind.AchievementEarned, earned[i].Id);
            guild.Clear();
            if (earned[i].Rare && _guild?.TryCollectGuildRecipients(connectionId, guild) == true)
            {
                for (int m = 0; m < guild.Count; m++)
                {
                    _notices.Notify(guild[m], SystemNoticeKind.GuildAchievement, name, earned[i].Id);
                }
            }
        }

        _sink.SendAchievementStatus(connectionId, isReply: false, AchievementResult.Ok, title, counters, ids);
    }

    private AchievementEntry EntryLocked(Guid characterId)
    {
        if (!_entries.TryGetValue(characterId, out AchievementEntry? entry))
        {
            entry = new AchievementEntry(characterId, _catalog);
            _entries[characterId] = entry;
        }

        return entry;
    }

    private static (uint[] Counters, string[] Earned) Snapshot(AchievementEntry entry) =>
        ([.. entry.Tally.Progress.Counters], entry.Tally.Progress.EarnedIds());

    private ulong[] OthersLocked(ulong connectionId)
    {
        List<ulong> others = new(_online.Count);
        foreach (ulong connection in _online.Keys)
        {
            if (connection != connectionId)
            {
                others.Add(connection);
            }
        }

        return [.. others];
    }
}
