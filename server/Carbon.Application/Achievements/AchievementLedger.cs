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
public sealed partial class AchievementLedger : IAchievementRecorder, IAchievementService, IPlayerPresenceObserver
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, AchievementEntry> _entries = [];
    private readonly Dictionary<ulong, AchievementEntry> _online = [];
    private readonly List<Task> _loads = [];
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
            int index = (int)counter;
            if (entry.IsCreative)
            {
                // Creative Mode gives nothing; the entry is still loaded so the chosen title shows.
            }
            else if (!entry.IsLoaded)
            {
                entry.Seeds[index] = Math.Max(entry.Seeds[index], value);
            }
            else if (value > entry.Counters[index])
            {
                entry.Counters[index] = value;
                entry.IsDirty = true;
                _ = this.EarnLocked(entry, counter, notify: false);
                connectionId = entry.ConnectionId;
                title = entry.TitleId;
                (counters, earned) = this.SnapshotLocked(entry);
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
            this.EntryLocked(characterId).IsCreative = creative;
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
                if (online.TitleId.Length > 0)
                {
                    names.Add(online.Name);
                    titles.Add(online.TitleId);
                }
            }

            if (entry.IsLoaded)
            {
                (counters, earned) = this.SnapshotLocked(entry);
                if (entry.TitleId.Length > 0)
                {
                    others = this.OthersLocked(connectionId);
                }
            }
        }

        _sink.SendPlayerTitles([connectionId], replace: true, [.. names], [.. titles]);
        if (counters is not null)
        {
            _sink.SendAchievementStatus(connectionId, isReply: false, AchievementResult.Ok, entry.TitleId, counters, earned);
            if (others.Length > 0)
            {
                _sink.SendPlayerTitles(others, replace: false, [characterName], [entry.TitleId]);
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

            if (!entry.IsLoaded)
            {
                result = AchievementResult.NotReady;
            }
            else if (action == AchievementAction.SelectTitle && !string.Equals(entry.TitleId, titleId, StringComparison.Ordinal))
            {
                if (titleId.Length > 0 && !this.HoldsLocked(entry, titleId))
                {
                    result = AchievementResult.NotEarned;
                }
                else
                {
                    entry.TitleId = titleId;
                    entry.IsDirty = true;
                    name = entry.Name;
                    everyone = [.. _online.Keys];
                }
            }

            (counters, earned) = this.SnapshotLocked(entry);
            title = entry.TitleId;
        }

        _sink.SendAchievementStatus(connectionId, isReply: true, result, title, counters, earned);
        if (everyone.Length > 0)
        {
            _sink.SendPlayerTitles(everyone, replace: false, [name], [title]);
        }

        this.StartLoad(entry);
    }

    private void Record(Guid characterId, AchievementCounter counter, uint amount, bool sum)
    {
        AchievementEntry entry;
        List<AchievementDefinition>? earned = null;
        lock (_gate)
        {
            entry = this.EntryLocked(characterId);
            if (entry.IsCreative || amount == 0U)
            {
                return;
            }

            if (ApplyLocked(entry, counter, amount, sum) && entry.IsLoaded)
            {
                earned = this.EarnLocked(entry, counter, notify: true);
            }
        }

        if (earned is not null)
        {
            this.Announce(entry, earned);
        }

        this.StartLoad(entry);
    }

    private static bool ApplyLocked(AchievementEntry entry, AchievementCounter counter, uint amount, bool sum)
    {
        int index = (int)counter;
        uint previous = entry.Counters[index];
        uint next = sum ? (previous > uint.MaxValue - amount ? uint.MaxValue : previous + amount) : Math.Max(previous, amount);
        if (next == previous)
        {
            return false;
        }

        entry.Counters[index] = next;
        entry.IsDirty = true;
        return true;
    }

    // Returns the newly earned achievements to announce, or null (the usual case, without allocating).
    private List<AchievementDefinition>? EarnLocked(AchievementEntry entry, AchievementCounter counter, bool notify)
    {
        List<AchievementDefinition>? fired = null;
        uint value = entry.Counters[(int)counter];
        ReadOnlySpan<AchievementDefinition> definitions = _catalog.For(counter);
        for (int i = 0; i < definitions.Length; i++)
        {
            AchievementDefinition definition = definitions[i];
            if (value < definition.Goal)
            {
                continue;
            }

            int index = _catalog.IndexOf(definition.Id);
            if (entry.Earned[index])
            {
                continue;
            }

            entry.Earned[index] = true;
            entry.IsDirty = true;
            if (notify)
            {
                (fired ??= []).Add(definition);
            }
        }

        return fired;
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
            title = entry.TitleId;
            (counters, ids) = this.SnapshotLocked(entry);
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

    private bool HoldsLocked(AchievementEntry entry, string titleId) =>
        _catalog.TryGetByTitle(titleId, out AchievementDefinition? definition) && entry.Earned[_catalog.IndexOf(definition!.Id)];

    private AchievementEntry EntryLocked(Guid characterId)
    {
        if (!_entries.TryGetValue(characterId, out AchievementEntry? entry))
        {
            entry = new AchievementEntry(characterId, _catalog.Achievements.Count);
            _entries[characterId] = entry;
        }

        return entry;
    }

    private (uint[] Counters, string[] Earned) SnapshotLocked(AchievementEntry entry)
    {
        List<string> earned = [];
        for (int i = 0; i < entry.Earned.Length; i++)
        {
            if (entry.Earned[i])
            {
                earned.Add(_catalog.Achievements[i].Id);
            }
        }

        return ([.. entry.Counters], [.. earned]);
    }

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
