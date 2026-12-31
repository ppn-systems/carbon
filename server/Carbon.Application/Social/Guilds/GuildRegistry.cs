// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Applications;
using Carbon.Application.Social.Membership;
using Carbon.Application.Social.State;
using Carbon.Progression.Achievements;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Guilds;

/// <summary>
/// Every guild (ADR-060): the used names and tags, who is in which guild and who is founding one, and what follows when a
/// character joins or leaves. The <c>Locked</c> methods need the service's gate.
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
                List<GuildMember> seats = [];
                for (int m = 0; m < record.Members.Count; m++)
                {
                    GuildMember member = record.Members[m];
                    if (!_guildOf.ContainsKey(member.CharacterId) && !seats.Exists(seat => seat.CharacterId == member.CharacterId))
                    {
                        seats.Add(member);
                    }
                }

                Guild guild = Guild.Restore(record.GuildId, record.Name, record.Tag, record.CreatedUtc, record.Notice, record.Renown, seats);
                foreach (GuildMember seat in seats)
                {
                    _guildOf[seat.CharacterId] = guild;
                }

                this.AddLocked(guild);
                _ = _names.Add(GuildNameRules.NameKey(guild.Name));
                _ = _tags.Add(guild.Tag);
            }
        }
    }

    /// <summary>Loads the pending applications, after the guilds: one of a member or to a guild that is gone is left out.</summary>
    public void LoadApplications(IReadOnlyList<GuildApplicationRecord> pending)
    {
        ArgumentNullException.ThrowIfNull(pending);
        lock (_state.Gate)
        {
            for (int i = 0; i < pending.Count; i++)
            {
                GuildApplicationRecord application = pending[i];
                if (_guilds.ContainsKey(application.GuildId) && !_guildOf.ContainsKey(application.CharacterId))
                {
                    _applications.Load(application);
                }
            }
        }
    }

    public bool TryGetLocked(Guid guildId, out Guild guild) => _guilds.TryGetValue(guildId, out guild!);

    public bool TryGetByTagLocked(string tag, out Guild guild) => _byTag.TryGetValue(tag, out guild!);

    public bool TryGetGuildOfLocked(Guid characterId, out Guild guild) => _guildOf.TryGetValue(characterId, out guild!);

    /// <summary>Gets whether a character is in a guild or founding one, so it cannot join another.</summary>
    public bool IsBoundLocked(Guid characterId) => _guildOf.ContainsKey(characterId) || _founding.Contains(characterId);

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

    /// <summary>Takes in a paid guild under its reserved name and tag; its founder is its first member.</summary>
    public void FoundLocked(Guild guild, HashSet<Guid> touchedGuildIds)
    {
        Guid founderId = guild.Members[0].CharacterId;
        _ = _founding.Remove(founderId);
        this.AddLocked(guild);
        this.MemberJoinedLocked(guild, founderId, touchedGuildIds);
    }

    /// <summary>
    /// Makes a character a member, unless the guild refuses them. <paramref name="touchedGuildIds"/> receives the guilds
    /// that lost an application of theirs.
    /// </summary>
    public GuildRefusal JoinLocked(Guild guild, GuildMember member, HashSet<Guid> touchedGuildIds)
    {
        GuildRefusal refusal = guild.Join(member);
        if (refusal == GuildRefusal.None)
        {
            this.MemberJoinedLocked(guild, member.CharacterId, touchedGuildIds);
        }

        return refusal;
    }

    /// <summary>Forgets that a character who left or was put out belongs to the guild, which stays.</summary>
    public void MemberLeftLocked(Guild guild, Guid characterId)
    {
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
        _state.Saves.Enqueue(stores => stores.Guilds.DeleteGuildAsync(id), id);
    }

    private void MemberJoinedLocked(Guild guild, Guid characterId, HashSet<Guid> touchedGuildIds)
    {
        _guildOf[characterId] = guild;
        _state.Achievements?.Reach(characterId, AchievementCounter.GuildJoined, 1U);

        _applications.ClearCharacter(characterId, touchedGuildIds);
        _state.Saves.EnqueueGuild(guild.ToRecord());
    }

    private void AddLocked(Guild guild)
    {
        _guilds[guild.Id] = guild;
        _byTag[guild.Tag] = guild;
    }
}
