// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social;

/// <summary>
/// Builds and sends what players see of guilds: guild info, tags, application views and notices to a guild (ADR-060,
/// ADR-066). The <c>Locked</c> methods need the service's gate; the <c>Send</c> methods must run outside it.
/// </summary>
internal sealed class GuildBroadcast(
    SocialState state,
    GuildRegistry registry,
    GuildApplicationBook applications,
    GuildDirectoryQueries directory,
    ISocialOutboundSink sink,
    Func<long> createCost)
{
    private readonly SocialState _state = state;
    private readonly GuildRegistry _registry = registry;
    private readonly GuildApplicationBook _applications = applications;
    private readonly GuildDirectoryQueries _directory = directory;
    private readonly ISocialOutboundSink _sink = sink;
    private readonly Func<long> _createCost = createCost;

    public void CollectOnlineMembersLocked(Guild guild, List<ulong> output)
    {
        for (int i = 0; i < guild.Members.Count; i++)
        {
            if (_state.ById.TryGetValue(guild.Members[i].CharacterId, out SocialMember? online))
            {
                output.Add(online.ConnectionId);
            }
        }
    }

    public void CollectOnlineOfficersLocked(Guild guild, List<ulong> output)
    {
        for (int i = 0; i < guild.Members.Count; i++)
        {
            GuildMember m = guild.Members[i];
            if (GuildPermissions.CanManageApplications(m.Rank) && _state.ById.TryGetValue(m.CharacterId, out SocialMember? online))
            {
                output.Add(online.ConnectionId);
            }
        }
    }

    public void CollectGuildInfosLocked(Guild guild, List<(ulong, GuildInfoView)> output)
    {
        int count = guild.Members.Count;
        string[] names = new string[count];
        byte[] ranks = new byte[count];
        byte[] online = new byte[count];
        ulong[] powers = new ulong[count];
        byte[] classIds = new byte[count];
        long[] lastOnline = new long[count];
        for (int i = 0; i < count; i++)
        {
            GuildMember m = guild.Members[i];
            names[i] = m.Name;
            ranks[i] = (byte)m.Rank;
            if (_state.ById.TryGetValue(m.CharacterId, out SocialMember? live))
            {
                online[i] = 1;
                powers[i] = live.Power;
                classIds[i] = live.ClassId;
                lastOnline[i] = 0L;
            }
            else
            {
                online[i] = 0;
                powers[i] = m.Power;
                classIds[i] = m.ClassId;
                lastOnline[i] = m.LastOnlineUnixSeconds;
            }
        }

        (ushort bxhRank, ulong totalPower) = _directory.ComputeRankAndPowerLocked(guild);
        long createdUnix = guild.CreatedUtc.ToUnixTimeSeconds();
        uint cost = this.CreateCost();
        for (int i = 0; i < count; i++)
        {
            if (_state.ById.TryGetValue(guild.Members[i].CharacterId, out SocialMember? member))
            {
                output.Add((member.ConnectionId, new GuildInfoView(
                    guild.Name,
                    guild.Tag,
                    guild.Members[i].Rank,
                    names,
                    ranks,
                    online,
                    cost,
                    powers,
                    classIds,
                    lastOnline,
                    createdUnix,
                    guild.Notice,
                    bxhRank,
                    totalPower)));
            }
        }
    }

    /// <summary>Gets what a player without a guild sees.</summary>
    public GuildInfoView EmptyInfo() => new(string.Empty, string.Empty, GuildRank.None, [], [], [], this.CreateCost(), [], [], [], 0L, string.Empty, 0, 0U);

    public (string[] Names, string[] Tags) BuildTagSnapshotLocked()
    {
        List<string> names = [];
        List<string> tags = [];
        foreach (SocialMember member in _state.ByConnection.Values)
        {
            if (_registry.TryGetGuildOfLocked(member.CharacterId, out Guild guild))
            {
                names.Add(member.Name);
                tags.Add(guild.Tag);
            }
        }

        return ([.. names], [.. tags]);
    }

    public GuildApplicationsView BuildApplicationsViewLocked(Guild guild)
    {
        List<GuildApplicationRecord> sorted = [.. _applications.Of(guild.Id)];
        sorted.Sort(static (a, b) => b.CreatedUtc.CompareTo(a.CreatedUtc));

        int n = sorted.Count;
        string[] names = new string[n];
        ulong[] powers = new ulong[n];
        byte[] classes = new byte[n];
        byte[] online = new byte[n];
        long[] appliedAt = new long[n];
        for (int i = 0; i < n; i++)
        {
            GuildApplicationRecord app = sorted[i];
            names[i] = app.CharacterName;
            appliedAt[i] = app.CreatedUtc.ToUnixTimeSeconds();
            if (_state.ById.TryGetValue(app.CharacterId, out SocialMember? onlineMember))
            {
                online[i] = 1;
                powers[i] = onlineMember.Power;
                classes[i] = onlineMember.ClassId;
            }
            else
            {
                online[i] = 0;
                powers[i] = app.Power;
                classes[i] = app.ClassId;
            }
        }

        return new GuildApplicationsView(names, powers, classes, online, appliedAt);
    }

    /// <summary>Collects the new application list of each guild in <paramref name="guildIds"/> that has officers online.</summary>
    public void CollectApplicationUpdatesLocked(HashSet<Guid> guildIds, List<(ulong[] Officers, GuildApplicationsView View)> output)
    {
        foreach (Guid guildId in guildIds)
        {
            if (_registry.TryGetLocked(guildId, out Guild guild))
            {
                List<ulong> officers = [];
                this.CollectOnlineOfficersLocked(guild, officers);
                if (officers.Count > 0)
                {
                    output.Add(([.. officers], this.BuildApplicationsViewLocked(guild)));
                }
            }
        }
    }

    /// <summary>Sends every online member the guild as it is now; a disbanded guild sends nothing.</summary>
    public void SendGuildInfo(Guild guild)
    {
        List<(ulong, GuildInfoView)> infos = [];
        lock (_state.Gate)
        {
            if (_registry.TryGetLocked(guild.Id, out _))
            {
                this.CollectGuildInfosLocked(guild, infos);
            }
        }

        this.SendInfos(infos);
    }

    public void SendInfos(List<(ulong Connection, GuildInfoView View)> infos)
    {
        for (int i = 0; i < infos.Count; i++)
        {
            _sink.SendGuildInfo(infos[i].Connection, infos[i].View);
        }
    }

    public void SendEmptyInfo(ulong connectionId) => _sink.SendGuildInfo(connectionId, this.EmptyInfo());

    public void SendApplications(ReadOnlySpan<ulong> officers, GuildApplicationsView view)
    {
        if (officers.Length > 0)
        {
            _sink.SendGuildApplications(officers, view);
        }
    }

    public void SendToOfficers(List<ulong> officers, GuildApplicationsView view) => this.SendApplications(CollectionsMarshal.AsSpan(officers), view);

    public void SendApplicationUpdates(List<(ulong[] Officers, GuildApplicationsView View)> updates)
    {
        for (int i = 0; i < updates.Count; i++)
        {
            this.SendApplications(updates[i].Officers, updates[i].View);
        }
    }

    public void SendNoApplications(ulong connectionId) => this.SendApplications([connectionId], new GuildApplicationsView([], [], [], [], []));

    /// <summary>Tells <paramref name="recipients"/> the tag of one character; empty clears it.</summary>
    public void SendTag(List<ulong> recipients, string name, string tag) => this.SendTags(recipients, [name], [tag]);

    public void SendTags(List<ulong> recipients, string[] names, string[] tags)
    {
        if (recipients.Count > 0)
        {
            _sink.SendGuildTags(CollectionsMarshal.AsSpan(recipients), replace: false, names, tags);
        }
    }

    /// <summary>Replaces every tag a player who has just entered knows.</summary>
    public void SendTagSnapshot(ulong connectionId, string[] names, string[] tags) => _sink.SendGuildTags([connectionId], replace: true, names, tags);

    public void NotifyAll(List<ulong> recipients, SystemNoticeKind kind, params string[] args)
    {
        for (int i = 0; i < recipients.Count; i++)
        {
            _state.Notices.Notify(recipients[i], kind, args);
        }
    }

    private uint CreateCost() => (uint)Math.Clamp(_createCost(), 0L, uint.MaxValue);
}
