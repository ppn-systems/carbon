// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Social.Guilds;

/// <summary>
/// A guild and its members (ADR-060, ADR-066, ADR-140). Every change of a member, the notice or the renown is made here
/// and judged here; what else is true of a character (whether they are in another guild or online) is the caller's to
/// know. Not thread-safe.
/// </summary>
public sealed class Guild
{
    private readonly GuildRoster _roster;

    private Guild(Guid id, string name, string tag, DateTimeOffset createdUtc, string notice, int renown, IEnumerable<GuildMember> members)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(tag);
        this.Id = id;
        this.Name = name;
        this.Tag = tag;
        this.CreatedUtc = createdUtc;
        this.Notice = notice ?? string.Empty;
        this.Renown = renown;
        _roster = new GuildRoster(members);
    }

    /// <summary>Gets the guild id.</summary>
    public Guid Id { get; }

    /// <summary>Gets the name.</summary>
    public string Name { get; }

    /// <summary>Gets the tag, upper case.</summary>
    public string Tag { get; }

    /// <summary>Gets when the guild was founded.</summary>
    public DateTimeOffset CreatedUtc { get; }

    /// <summary>Gets the notice (MOTD), empty without one.</summary>
    public string Notice { get; private set; }

    /// <summary>Gets the renown from guild wars (ADR-097).</summary>
    public int Renown { get; private set; }

    /// <summary>Gets the members in the order they joined.</summary>
    public ReadOnlyCollection<GuildMember> Members => _roster.Members;

    /// <summary>Gets whether no seat is left.</summary>
    public bool IsFull => _roster.Count >= SocialLimits.MaxGuildMembers;

    /// <summary>Founds a guild: it starts with its founder, who leads it.</summary>
    public static Guild Found(Guid id, string name, string tag, DateTimeOffset createdUtc, GuildMember founder)
    {
        ArgumentNullException.ThrowIfNull(founder);
        return new Guild(id, name, tag, createdUtc, string.Empty, 0, [founder with { Rank = GuildRank.Leader }]);
    }

    /// <summary>Makes a guild from what was saved. Its members are taken as they are, whatever the limits are now.</summary>
    public static Guild Restore(
        Guid id, string name, string tag, DateTimeOffset createdUtc, string notice, int renown, IReadOnlyList<GuildMember> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        return new Guild(id, name, tag, createdUtc, notice, renown, members);
    }

    /// <summary>Gets the rank of a character, <see cref="GuildRank.None"/> for one who is not a member.</summary>
    public GuildRank RankOf(Guid characterId)
    {
        int seat = _roster.SeatOf(characterId);
        return seat < 0 ? GuildRank.None : _roster[seat].Rank;
    }

    /// <summary>Finds a member by character.</summary>
    public bool TryGetMember(Guid characterId, out GuildMember member) => this.TryGetSeated(_roster.SeatOf(characterId), out member);

    /// <summary>Finds a member by name, ignoring case.</summary>
    public bool TryGetMember(string name, out GuildMember member) => this.TryGetSeated(_roster.SeatOf(name), out member);

    /// <summary>Takes a new member in, with the rank they are given.</summary>
    public GuildRefusal Join(GuildMember recruit)
    {
        ArgumentNullException.ThrowIfNull(recruit);
        if (_roster.SeatOf(recruit.CharacterId) >= 0)
        {
            return GuildRefusal.AlreadyMember;
        }

        if (this.IsFull)
        {
            return GuildRefusal.Full;
        }

        _roster.Add(recruit);
        return GuildRefusal.None;
    }

    /// <summary>
    /// Lets a member go. The only member stays seated and is answered <see cref="GuildRefusal.LastMember"/>, so that
    /// whoever disbands the guild still knows who was in it.
    /// </summary>
    public GuildRefusal Leave(Guid characterId)
    {
        int i = _roster.SeatOf(characterId);
        if (i < 0)
        {
            return GuildRefusal.NotMember;
        }

        if (!GuildPermissions.CanLeave(_roster[i].Rank, _roster.Count))
        {
            return GuildRefusal.NotPermitted;
        }

        if (_roster.Count <= 1)
        {
            return GuildRefusal.LastMember;
        }

        _roster.Remove(i);
        return GuildRefusal.None;
    }

    /// <summary>Puts a member out.</summary>
    public GuildRefusal Kick(Guid actorId, Guid targetId)
    {
        GuildRefusal refusal = this.JudgeOther(actorId, targetId, GuildPermissions.CanKick, out _, out int target);
        if (refusal == GuildRefusal.None)
        {
            _roster.Remove(target);
        }

        return refusal;
    }

    /// <summary>Makes a member an officer.</summary>
    public GuildRefusal Promote(Guid actorId, Guid targetId)
    {
        GuildRefusal refusal = this.JudgeOther(actorId, targetId, GuildPermissions.CanPromote, out _, out int target);
        if (refusal == GuildRefusal.None)
        {
            _roster.Rank(target, GuildRank.Officer);
        }

        return refusal;
    }

    /// <summary>Makes an officer a member.</summary>
    public GuildRefusal Demote(Guid actorId, Guid targetId)
    {
        GuildRefusal refusal = this.JudgeOther(actorId, targetId, GuildPermissions.CanDemote, out _, out int target);
        if (refusal == GuildRefusal.None)
        {
            _roster.Rank(target, GuildRank.Member);
        }

        return refusal;
    }

    /// <summary>Makes another member the leader; the one who led becomes an officer.</summary>
    public GuildRefusal HandOverLead(Guid actorId, Guid targetId)
    {
        GuildRefusal refusal = this.JudgeOther(
            actorId, targetId, static (leader, _) => GuildPermissions.CanTransferLead(leader), out int actor, out int target);
        if (refusal == GuildRefusal.None)
        {
            _roster.Rank(target, GuildRank.Leader);
            _roster.Rank(actor, GuildRank.Officer);
        }

        return refusal;
    }

    /// <summary>Sets the notice; the text is already cleaned.</summary>
    public GuildRefusal SetNotice(Guid editorId, string notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        int i = _roster.SeatOf(editorId);
        if (i < 0)
        {
            return GuildRefusal.NotMember;
        }

        if (!GuildPermissions.CanEditNotice(_roster[i].Rank))
        {
            return GuildRefusal.NotPermitted;
        }

        this.Notice = notice;
        return GuildRefusal.None;
    }

    /// <summary>Adds renown won in a guild war.</summary>
    public void AddRenown(int renown) => this.Renown += renown;

    /// <summary>Brings what a member is shown as up to date; a character who is not a member is ignored.</summary>
    /// <param name="characterId">Whose.</param>
    /// <param name="name">Character name.</param>
    /// <param name="power">Character power.</param>
    /// <param name="classId">Character class id byte.</param>
    /// <param name="lastOnlineUnixSeconds">When they were last seen offline, or 0 while online.</param>
    public void Refresh(Guid characterId, string name, ulong power, byte classId, long lastOnlineUnixSeconds)
    {
        int i = _roster.SeatOf(characterId);
        if (i >= 0)
        {
            _roster.Replace(i, _roster[i] with { Name = name, Power = power, ClassId = classId, LastOnlineUnixSeconds = lastOnlineUnixSeconds });
        }
    }

    private GuildRefusal JudgeOther(Guid actorId, Guid targetId, Func<GuildRank, GuildRank, bool> may, out int actor, out int target)
    {
        actor = _roster.SeatOf(actorId);
        target = _roster.SeatOf(targetId);
        return actor < 0 || target < 0 ? GuildRefusal.NotMember
            : actor == target || !may(_roster[actor].Rank, _roster[target].Rank) ? GuildRefusal.NotPermitted
            : GuildRefusal.None;
    }

    private bool TryGetSeated(int seat, out GuildMember member)
    {
        member = seat < 0 ? null! : _roster[seat];
        return seat >= 0;
    }
}
