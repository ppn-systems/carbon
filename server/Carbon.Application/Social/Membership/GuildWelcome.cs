// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Social;
using Carbon.Application.Social.Applications;
using Carbon.Progression.Achievements;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership;

/// <summary>What a player who enters is told about guilds: their own, the lists an officer keeps, and everyone's tags.</summary>
internal sealed class GuildWelcome(SocialState state, GuildRegistry registry, GuildMessages messages, ApplicationMessages applications)
{
    public Greeting CaptureLocked(SocialMember member)
    {
        List<(ulong, GuildInfoView)> infos = [];
        GuildApplicationsView? applicationsView = null;
        string ownTag = string.Empty;
        if (registry.TryGetGuildOfLocked(member.CharacterId, out Guild guild))
        {
            ownTag = guild.Tag;
            messages.CollectGuildInfosLocked(guild, infos);
            if (GuildPermissions.CanManageApplications(guild.RankOf(member.CharacterId)))
            {
                applicationsView = applications.BuildViewLocked(guild);
            }
        }
        else
        {
            infos.Add((member.ConnectionId, messages.EmptyInfo()));
        }

        (string[] names, string[] tags) = messages.BuildTagSnapshotLocked();
        List<ulong> everyoneElse = [];
        foreach (ulong connection in state.ByConnection.Keys)
        {
            if (connection != member.ConnectionId)
            {
                everyoneElse.Add(connection);
            }
        }

        return new Greeting(member, ownTag, infos, applicationsView, names, tags, everyoneElse);
    }

    // ADR-108 D2: a guild the character already has counts, without a notice.
    public void SeedAchievement(Greeting greeting) =>
        state.Achievements?.Seed(greeting.Member.CharacterId, AchievementCounter.GuildJoined, greeting.OwnTag.Length > 0 ? 1U : 0U);

    public void Send(Greeting greeting)
    {
        messages.SendInfos(greeting.Infos);
        if (greeting.Applications is not null)
        {
            applications.Send([greeting.Member.ConnectionId], greeting.Applications);
        }

        messages.SendTagSnapshot(greeting.Member.ConnectionId, greeting.Names, greeting.Tags);
        if (greeting.OwnTag.Length > 0)
        {
            messages.SendTag(greeting.EveryoneElse, greeting.Member.Name, greeting.OwnTag);
        }
    }

    internal sealed record Greeting(
        SocialMember Member,
        string OwnTag,
        List<(ulong, GuildInfoView)> Infos,
        GuildApplicationsView? Applications,
        string[] Names,
        string[] Tags,
        List<ulong> EveryoneElse);
}
