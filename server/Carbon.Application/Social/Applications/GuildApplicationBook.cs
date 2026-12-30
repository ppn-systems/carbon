// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.State;

namespace Carbon.Application.Social.Applications;

/// <summary>
/// The open join applications (ADR-066), by guild and by character, and the writes that keep the store in step. Guarded by
/// the service's gate.
/// </summary>
internal sealed class GuildApplicationBook(SocialSaveQueue saves)
{
    private readonly SocialSaveQueue _saves = saves;
    private readonly Dictionary<Guid, List<GuildApplicationRecord>> _byGuild = [];
    private readonly Dictionary<Guid, HashSet<Guid>> _byCharacter = [];

    /// <summary>Gets the applications to a guild, in the order they came.</summary>
    public IReadOnlyList<GuildApplicationRecord> Of(Guid guildId) =>
        _byGuild.TryGetValue(guildId, out List<GuildApplicationRecord>? list) ? list : [];

    /// <summary>Gets the guilds a character has applied to, or <see langword="null"/> when none.</summary>
    public IReadOnlySet<Guid>? GuildsAppliedTo(Guid characterId) =>
        _byCharacter.TryGetValue(characterId, out HashSet<Guid>? guildIds) ? guildIds : null;

    public GuildApplicationRecord? Find(Guid guildId, string applicantName)
    {
        IReadOnlyList<GuildApplicationRecord> list = this.Of(guildId);
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].CharacterName, applicantName, StringComparison.OrdinalIgnoreCase))
            {
                return list[i];
            }
        }

        return null;
    }

    /// <summary>Takes in an application the store already holds (boot).</summary>
    public void Load(GuildApplicationRecord application)
    {
        if (!_byGuild.TryGetValue(application.GuildId, out List<GuildApplicationRecord>? byGuild))
        {
            byGuild = [];
            _byGuild[application.GuildId] = byGuild;
        }

        int existing = byGuild.FindIndex(a => a.CharacterId == application.CharacterId);
        if (existing >= 0)
        {
            byGuild[existing] = application;
        }
        else
        {
            byGuild.Add(application);
        }

        if (!_byCharacter.TryGetValue(application.CharacterId, out HashSet<Guid>? byCharacter))
        {
            byCharacter = [];
            _byCharacter[application.CharacterId] = byCharacter;
        }

        _ = byCharacter.Add(application.GuildId);
    }

    /// <summary>Takes in a new application and queues its save.</summary>
    public void File(GuildApplicationRecord application)
    {
        this.Load(application);
        _saves.Enqueue(stores => stores.Applications.UpsertGuildApplicationAsync(application), application.GuildId, application.CharacterId);
    }

    /// <summary>Drops one application and queues its delete; <see langword="false"/> when there is none.</summary>
    public bool Withdraw(Guid guildId, Guid characterId)
    {
        if (!_byGuild.TryGetValue(guildId, out List<GuildApplicationRecord>? byGuild) || byGuild.RemoveAll(a => a.CharacterId == characterId) == 0)
        {
            return false;
        }

        if (byGuild.Count == 0)
        {
            _ = _byGuild.Remove(guildId);
        }

        this.ForgetGuildOf(characterId, guildId);
        _saves.Enqueue(stores => stores.Applications.DeleteGuildApplicationAsync(guildId, characterId), guildId, characterId);
        return true;
    }

    /// <summary>Drops every application of a character, who has joined a guild, and queues the delete.</summary>
    public void ClearCharacter(Guid characterId, HashSet<Guid> touchedGuildIds)
    {
        if (!_byCharacter.Remove(characterId, out HashSet<Guid>? guildIds))
        {
            return;
        }

        foreach (Guid guildId in guildIds)
        {
            _ = touchedGuildIds.Add(guildId);
            if (_byGuild.TryGetValue(guildId, out List<GuildApplicationRecord>? byGuild))
            {
                _ = byGuild.RemoveAll(a => a.CharacterId == characterId);
                if (byGuild.Count == 0)
                {
                    _ = _byGuild.Remove(guildId);
                }
            }
        }

        _saves.Enqueue(stores => stores.Applications.DeleteGuildApplicationsForCharacterAsync(characterId), characterId);
    }

    /// <summary>Drops the applications to a disbanded guild; deleting the guild deletes their rows.</summary>
    public void ClearGuild(Guid guildId)
    {
        if (!_byGuild.Remove(guildId, out List<GuildApplicationRecord>? byGuild))
        {
            return;
        }

        for (int i = 0; i < byGuild.Count; i++)
        {
            this.ForgetGuildOf(byGuild[i].CharacterId, guildId);
        }
    }

    private void ForgetGuildOf(Guid characterId, Guid guildId)
    {
        if (_byCharacter.TryGetValue(characterId, out HashSet<Guid>? byCharacter))
        {
            _ = byCharacter.Remove(guildId);
            if (byCharacter.Count == 0)
            {
                _ = _byCharacter.Remove(characterId);
            }
        }
    }
}
