// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
/// Everything friends and guilds share (ADR-060): the online roster, every guild, the one gate that guards them all,
/// and the save queue drained in the order the changes were made.
/// </summary>
internal sealed class SocialState : IDisposable
{
    private readonly ISocialStore? _store;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _saveGate = new(1, 1);

    public SocialState(ISystemNoticeService notices, ISocialStore? store, ILogger logger)
    {
        this.Notices = notices;
        _store = store;
        _logger = logger;
    }

    public Lock Gate { get; } = new();

    public ISystemNoticeService Notices { get; }

    public ISocialStore? Store => _store;

    public ILogger Logger => _logger;

    public Dictionary<ulong, SocialMember> ByConnection { get; } = [];

    public Dictionary<Guid, SocialMember> ById { get; } = [];

    public Dictionary<string, SocialMember> ByName { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<Guid, Guild> Guilds { get; } = [];

    public Dictionary<Guid, Guild> GuildOf { get; } = [];

    public HashSet<string> GuildNames { get; } = new(StringComparer.Ordinal);

    public HashSet<string> GuildTags { get; } = new(StringComparer.Ordinal);

    public HashSet<Guid> Founding { get; } = [];

    public ConcurrentQueue<Func<ISocialStore, Task>> Saves { get; } = new();

    public void Dispose() => _saveGate.Dispose();

    public async Task DrainSavesAsync()
    {
        if (_store is null)
        {
            while (this.Saves.TryDequeue(out _))
            {
            }

            return;
        }

        await _saveGate.WaitAsync().ConfigureAwait(false);
        try
        {
            // Saves were queued under the gate, so draining in queue order writes them in the order they happened.
            while (this.Saves.TryDequeue(out Func<ISocialStore, Task>? save))
            {
                try
                {
                    await save(_store).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    LogStoreFailure(_logger, Guid.Empty, ex);
                }
            }
        }
        finally
        {
            _ = _saveGate.Release();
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

    public static void LogStoreFailure(ILogger logger, Guid characterId, Exception ex)
    {
        if (logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning(ex, "Social store failed (character {CharacterId}).", characterId);
        }
    }
}
