// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Social;

/// <summary>
/// Every guild (ADR-060): the used names and tags, who is in which guild and who is founding one, and the one place where a
/// character becomes a member. The <c>Locked</c> methods need the service's gate.
/// </summary>
internal sealed class GuildRegistry(SocialState state, GuildApplicationBook applications)
{
    private readonly SocialState _state = state;
    private readonly GuildApplicationBook _applications = applications;
    private readonly Dictionary<Guid, Guild> _guilds = [];
    private readonly Dictionary<string, Guild> _byTag = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, Guild> _guildOf = [];
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);
    private readonly HashSet<string> _tags = new(StringComparer.Ordinal);
    private readonly HashSet<Guid> _founding = [];

    /// <summary>Gets the number of guilds.</summary>
    public int Count
    {
        get
        {
            lock (_state.Gate)
            {
                return _guilds.Count;
            }
        }
    }

    /// <summary>Gets every guild. Under the gate.</summary>
    public Dictionary<Guid, Guild>.ValueCollection AllLocked => _guilds.Values;

    /// <summary>Loads the saved guilds (boot, before any player enters).</summary>
    public void Load(IReadOnlyList<GuildRecord> guilds)
    {
        ArgumentNullException.ThrowIfNull(guilds);
        lock (_state.Gate)
        {
            for (int i = 0; i < guilds.Count; i++)
            {
                GuildRecord record = guilds[i];
                Guild guild = new(record.GuildId, record.Name, record.Tag, record.CreatedUtc, record.Notice, record.Renown);
                for (int m = 0; m < record.Members.Count; m++)
                {
                    GuildMemberRecord member = record.Members[m];
                    if (_guildOf.TryAdd(member.CharacterId, guild))
                    {
                        guild.Seat(member);
                    }
                }

                this.AddLocked(guild);
                _ = _names.Add(GuildNameRules.NameKey(guild.Name));
                _ = _tags.Add(guild.Tag);
            }
        }
    }

    public bool TryGetLocked(Guid guildId, out Guild guild) => _guilds.TryGetValue(guildId, out guild!);

    public bool TryGetByTagLocked(string tag, out Guild guild) => _byTag.TryGetValue(tag, out guild!);

    public bool TryGetGuildOfLocked(Guid characterId, out Guild guild) => _guildOf.TryGetValue(characterId, out guild!);

    /// <summary>Gets whether a character is in a guild or founding one, so it cannot join another.</summary>
    public bool IsBoundLocked(Guid characterId) => _guildOf.ContainsKey(characterId) || _founding.Contains(characterId);

    /// <summary>
    /// Finds the online member behind a connection, their guild and whether <paramref name="may"/> allows their rank (given
    /// the member count), and tells them why not.
    /// </summary>
    public bool TryGetActorLocked(ulong connectionId, Func<GuildRank, int, bool> may, out GuildActor actor)
    {
        actor = default;
        if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
        {
            return false;
        }

        if (!_guildOf.TryGetValue(me.CharacterId, out Guild? guild))
        {
            _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
            return false;
        }

        if (!may(guild.RankOf(me.CharacterId), guild.Members.Count))
        {
            _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
            return false;
        }

        actor = new GuildActor(me, guild);
        return true;
    }

    /// <summary>Holds a name, a tag and the founder while the founding is paid; <see langword="false"/> when taken.</summary>
    public bool TryReserveLocked(string nameKey, string tag, Guid founderId)
    {
        if (_names.Contains(nameKey) || _tags.Contains(tag))
        {
            return false;
        }

        _ = _names.Add(nameKey);
        _ = _tags.Add(tag);
        _ = _founding.Add(founderId);
        return true;
    }

    /// <summary>Gives back a name and a tag whose founding was not paid.</summary>
    public void ReleaseLocked(string nameKey, string tag, Guid founderId)
    {
        _ = _names.Remove(nameKey);
        _ = _tags.Remove(tag);
        _ = _founding.Remove(founderId);
    }

    /// <summary>Takes in a paid guild under its reserved name and tag, with its founder as the first member.</summary>
    public void FoundLocked(Guild guild, GuildMemberRecord founder, HashSet<Guid> touchedGuildIds)
    {
        _ = _founding.Remove(founder.CharacterId);
        this.AddLocked(guild);
        this.JoinLocked(guild, founder, touchedGuildIds);
    }

    /// <summary>
    /// Makes a character a member: the only place that does. <paramref name="touchedGuildIds"/> receives the guilds that
    /// lost an application of theirs.
    /// </summary>
    public void JoinLocked(Guild guild, GuildMemberRecord member, HashSet<Guid> touchedGuildIds)
    {
        guild.Seat(member);
        _guildOf[member.CharacterId] = guild;
        _state.Achievements?.Reach(member.CharacterId, AchievementCounter.GuildJoined, 1U);

        _applications.ClearCharacter(member.CharacterId, touchedGuildIds);
        _state.Saves.EnqueueGuild(guild.ToRecord());
    }

    /// <summary>Takes a member out of a guild that stays.</summary>
    public void LeaveLocked(Guild guild, Guid characterId)
    {
        guild.Remove(characterId);
        _ = _guildOf.Remove(characterId);
        _state.Saves.EnqueueGuild(guild.ToRecord());
    }

    /// <summary>Removes a guild and frees its name and tag; its member list stays for the caller.</summary>
    public void DisbandLocked(Guild guild)
    {
        _ = _guilds.Remove(guild.Id);
        _ = _byTag.Remove(guild.Tag);
        _ = _names.Remove(GuildNameRules.NameKey(guild.Name));
        _ = _tags.Remove(guild.Tag);
        for (int i = 0; i < guild.Members.Count; i++)
        {
            _ = _guildOf.Remove(guild.Members[i].CharacterId);
        }

        _applications.ClearGuild(guild.Id);
        Guid id = guild.Id;
        _state.Saves.Enqueue(store => store.DeleteGuildAsync(id), id);
    }

    private void AddLocked(Guild guild)
    {
        _guilds[guild.Id] = guild;
        _byTag[guild.Tag] = guild;
    }
}
