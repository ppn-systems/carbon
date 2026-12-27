// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership;

/// <summary>
/// What players are told about guilds and tags (ADR-060, ADR-066). The <c>Locked</c> methods need the social gate; the
/// <c>Send</c> methods run outside it.
/// </summary>
internal sealed class GuildMessages(
    SocialState state,
    GuildRegistry registry,
    ShownCharacters shown,
    GuildDirectoryQueries directory,
    ISocialOutboundSink sink,
    Func<long> createCost)
{
    public void CollectOnlineMembersLocked(Guild guild, List<ulong> output)
    {
        for (int i = 0; i < guild.Members.Count; i++)
        {
            if (state.ById.TryGetValue(guild.Members[i].CharacterId, out SocialMember? online))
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
        ulong[] connections = new ulong[count];
        for (int i = 0; i < count; i++)
        {
            GuildMember member = guild.Members[i];
            ShownCharacter seen = shown.ShownLocked(member.CharacterId, member.Name, member.Power, member.ClassId, member.LastOnlineUnixSeconds);
            names[i] = member.Name;
            ranks[i] = (byte)member.Rank;
            online[i] = seen.Online ? (byte)1 : (byte)0;
            powers[i] = seen.Power;
            classIds[i] = seen.ClassId;
            lastOnline[i] = seen.LastOnlineUnixSeconds;
            connections[i] = seen.ConnectionId;
        }

        (ushort leaderboardRank, ulong totalPower) = directory.ComputeRankAndPowerLocked(guild);
        long createdUnix = guild.CreatedUtc.ToUnixTimeSeconds();
        uint cost = this.CreateCost();
        for (int i = 0; i < count; i++)
        {
            if (connections[i] != 0UL)
            {
                output.Add((connections[i], new GuildInfoView(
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
                    leaderboardRank,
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
        foreach (SocialMember member in state.ByConnection.Values)
        {
            if (registry.TryGetGuildOfLocked(member.CharacterId, out Guild guild))
            {
                names.Add(member.Name);
                tags.Add(guild.Tag);
            }
        }

        return ([.. names], [.. tags]);
    }

    /// <summary>Sends every online member the guild as it is now; a disbanded guild sends nothing.</summary>
    public void SendGuildChangedEvent(Guild guild)
    {
        List<(ulong, GuildInfoView)> infos = [];
        lock (state.Gate)
        {
            if (registry.TryGetLocked(guild.Id, out _))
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
            sink.SendGuildChangedEvent(infos[i].Connection, infos[i].View);
        }
    }

    public void SendEmptyInfo(ulong connectionId) => sink.SendGuildChangedEvent(connectionId, this.EmptyInfo());

    /// <summary>Tells <paramref name="recipients"/> the tag of one character; empty clears it.</summary>
    public void SendTag(List<ulong> recipients, string name, string tag) => this.SendTags(recipients, [name], [tag]);

    public void SendTags(List<ulong> recipients, string[] names, string[] tags)
    {
        if (recipients.Count > 0)
        {
            sink.SendGuildTags(CollectionsMarshal.AsSpan(recipients), replace: false, names, tags);
        }
    }

    /// <summary>Replaces every tag a player who has just entered knows.</summary>
    public void SendTagSnapshot(ulong connectionId, string[] names, string[] tags) => sink.SendGuildTags([connectionId], replace: true, names, tags);

    private uint CreateCost() => (uint)Math.Clamp(createCost(), 0L, uint.MaxValue);
}
