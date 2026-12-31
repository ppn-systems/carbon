// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Chat;
using Carbon.Application.Data.Stores.Social;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Social.State;

/// <summary>
/// Everything friends and guilds share (ADR-060): the online roster, the one gate that guards all social state, and the
/// save queue drained in the order the changes were made.
/// </summary>
internal sealed class SocialState : IDisposable
{
    private readonly SocialStores? _stores;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _saveGate = new(1, 1);

    public SocialState(ISystemNoticeService notices, SocialStores? stores, ILogger logger, TimeProvider time)
    {
        this.Saves = new SocialSaveQueue(time);
        this.Notices = notices;
        _stores = stores;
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

    public void Dispose() => _saveGate.Dispose();

    /// <summary>Writes the queued saves; see <see cref="SocialSaveQueue.DrainAsync"/>.</summary>
    public async Task DrainSavesAsync(bool retry = false)
    {
        if (_stores is null)
        {
            this.Saves.Clear();
            return;
        }

        await _saveGate.WaitAsync().ConfigureAwait(false);
        try
        {
            // Saves were queued under the gate, so draining in queue order writes them in the order they happened.
            await this.Saves.DrainAsync(_stores, retry, _logger).ConfigureAwait(false);
        }
        finally
        {
            _ = _saveGate.Release();
        }
    }

    /// <summary>Whether this member is still the session of its connection; call it under <see cref="Gate"/>.</summary>
    public bool IsCurrentLocked(SocialMember member) =>
        this.ByConnection.TryGetValue(member.ConnectionId, out SocialMember? current) && current == member;

    public void NotifyAll(List<ulong> recipients, SystemNoticeKind kind, params string[] args)
    {
        for (int i = 0; i < recipients.Count; i++)
        {
            this.Notices.Notify(recipients[i], kind, args);
        }
    }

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
