// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Achievements;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Social;

/// <summary>
/// Everything friends and guilds share (ADR-060): the online roster, the one gate that guards all social state, and the
/// save queue drained in the order the changes were made.
/// </summary>
internal sealed class SocialState : IDisposable
{
    private readonly ISocialStore? _store;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _saveGate = new(1, 1);

    public SocialState(ISystemNoticeService notices, ISocialStore? store, ILogger logger, TimeProvider time)
    {
        this.Saves = new SocialSaveQueue(time);
        this.Notices = notices;
        _store = store;
        _logger = logger;
    }

    public Lock Gate { get; } = new();

    public ISystemNoticeService Notices { get; }

    public ILogger Logger => _logger;

    public Dictionary<ulong, SocialMember> ByConnection { get; } = [];

    public Dictionary<Guid, SocialMember> ById { get; } = [];

    public Dictionary<string, SocialMember> ByName { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Counts friends and guild membership (ADR-108); <see langword="null"/> turns it off.</summary>
    public IAchievementRecorder? Achievements { get; set; }

    public SocialSaveQueue Saves { get; }

    // One per guild: vault operations (ADR-085) and membership changes take turns. Taken before Gate, never under it.
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _guildLocks = new();

    public async Task<SemaphoreSlim> LockGuildAsync(Guid guildId)
    {
        SemaphoreSlim guildLock = _guildLocks.GetOrAdd(guildId, static _ => new SemaphoreSlim(1, 1));
        await guildLock.WaitAsync().ConfigureAwait(false);
        return guildLock;
    }

    public void Dispose()
    {
        _saveGate.Dispose();
        foreach (SemaphoreSlim guildLock in _guildLocks.Values)
        {
            guildLock.Dispose();
        }
    }

    /// <summary>Writes the queued saves; see <see cref="SocialSaveQueue.DrainAsync"/>.</summary>
    public async Task DrainSavesAsync(bool retry = false)
    {
        if (_store is null)
        {
            this.Saves.Clear();
            return;
        }

        await _saveGate.WaitAsync().ConfigureAwait(false);
        try
        {
            // Saves were queued under the gate, so draining in queue order writes them in the order they happened.
            await this.Saves.DrainAsync(_store, retry, _logger).ConfigureAwait(false);
        }
        finally
        {
            _ = _saveGate.Release();
        }
    }

    /// <summary>Whether this member is still the session of its connection; call it under <see cref="Gate"/>.</summary>
    public bool IsCurrentLocked(SocialMember member) =>
        this.ByConnection.TryGetValue(member.ConnectionId, out SocialMember? current) && current == member;

    public ValueTask RefuseAsync(ulong connectionId, SystemNoticeKind kind, params string[] args)
    {
        this.Notices.Notify(connectionId, kind, args);
        return ValueTask.CompletedTask;
    }

    public static string ShortName(string? name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length > ChatLimits.MaxNameLength ? trimmed[..ChatLimits.MaxNameLength] : trimmed;
    }
}
