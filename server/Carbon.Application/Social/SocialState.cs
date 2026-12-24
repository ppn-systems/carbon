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

    public Dictionary<string, Guild> GuildByTag { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<Guid, Guild> GuildOf { get; } = [];

    public Dictionary<Guid, List<GuildApplicationRecord>> ApplicationsByGuild { get; } = [];

    public Dictionary<Guid, HashSet<Guid>> ApplicationsByCharacter { get; } = [];

    public HashSet<string> GuildNames { get; } = new(StringComparer.Ordinal);

    public HashSet<string> GuildTags { get; } = new(StringComparer.Ordinal);

    /// <summary>Counts friends and guild membership (ADR-108); <see langword="null"/> turns it off.</summary>
    public IAchievementRecorder? Achievements { get; set; }

    public HashSet<Guid> Founding { get; } = [];

    public ConcurrentQueue<Func<ISocialStore, Task>> Saves { get; } = new();

    // One per guild: vault operations (ADR-085) and membership changes take turns. Taken before Gate, never under it.
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _guildLocks = new();

    public async Task<SemaphoreSlim> LockGuildAsync(Guid guildId)
    {
        SemaphoreSlim guildLock = _guildLocks.GetOrAdd(guildId, static _ => new SemaphoreSlim(1, 1));
        await guildLock.WaitAsync().ConfigureAwait(false);
        return guildLock;
    }

    public void AddApplicationLocked(GuildApplicationRecord app)
    {
        if (!this.ApplicationsByGuild.TryGetValue(app.GuildId, out List<GuildApplicationRecord>? byGuild))
        {
            byGuild = [];
            this.ApplicationsByGuild[app.GuildId] = byGuild;
        }

        int existingIdx = -1;
        for (int i = 0; i < byGuild.Count; i++)
        {
            if (byGuild[i].CharacterId == app.CharacterId)
            {
                existingIdx = i;
                break;
            }
        }

        if (existingIdx >= 0)
        {
            byGuild[existingIdx] = app;
        }
        else
        {
            byGuild.Add(app);
        }

        if (!this.ApplicationsByCharacter.TryGetValue(app.CharacterId, out HashSet<Guid>? byChar))
        {
            byChar = [];
            this.ApplicationsByCharacter[app.CharacterId] = byChar;
        }

        _ = byChar.Add(app.GuildId);
    }

    public bool RemoveApplicationLocked(Guid guildId, Guid characterId)
    {
        bool removed = false;
        if (this.ApplicationsByGuild.TryGetValue(guildId, out List<GuildApplicationRecord>? byGuild))
        {
            for (int i = byGuild.Count - 1; i >= 0; i--)
            {
                if (byGuild[i].CharacterId == characterId)
                {
                    byGuild.RemoveAt(i);
                    removed = true;
                }
            }

            if (byGuild.Count == 0)
            {
                _ = this.ApplicationsByGuild.Remove(guildId);
            }
        }

        if (this.ApplicationsByCharacter.TryGetValue(characterId, out HashSet<Guid>? byChar))
        {
            _ = byChar.Remove(guildId);
            if (byChar.Count == 0)
            {
                _ = this.ApplicationsByCharacter.Remove(characterId);
            }
        }

        return removed;
    }

    public void ClearApplicationsForCharacterLocked(Guid characterId, HashSet<Guid> touchedGuildIds)
    {
        if (!this.ApplicationsByCharacter.Remove(characterId, out HashSet<Guid>? guildIds))
        {
            return;
        }

        foreach (Guid guildId in guildIds)
        {
            _ = touchedGuildIds.Add(guildId);
            if (this.ApplicationsByGuild.TryGetValue(guildId, out List<GuildApplicationRecord>? byGuild))
            {
                for (int i = byGuild.Count - 1; i >= 0; i--)
                {
                    if (byGuild[i].CharacterId == characterId)
                    {
                        byGuild.RemoveAt(i);
                    }
                }

                if (byGuild.Count == 0)
                {
                    _ = this.ApplicationsByGuild.Remove(guildId);
                }
            }
        }

        this.Saves.Enqueue(store => store.DeleteGuildApplicationsForCharacterAsync(characterId));
    }

    public void ClearApplicationsForGuildLocked(Guid guildId)
    {
        if (!this.ApplicationsByGuild.Remove(guildId, out List<GuildApplicationRecord>? byGuild))
        {
            return;
        }

        for (int i = 0; i < byGuild.Count; i++)
        {
            Guid charId = byGuild[i].CharacterId;
            if (this.ApplicationsByCharacter.TryGetValue(charId, out HashSet<Guid>? byChar))
            {
                _ = byChar.Remove(guildId);
                if (byChar.Count == 0)
                {
                    _ = this.ApplicationsByCharacter.Remove(charId);
                }
            }
        }
    }

    public void Dispose()
    {
        _saveGate.Dispose();
        foreach (SemaphoreSlim guildLock in _guildLocks.Values)
        {
            guildLock.Dispose();
        }
    }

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
