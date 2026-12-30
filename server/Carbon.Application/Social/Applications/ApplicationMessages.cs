// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Applications;

/// <summary>
/// What players are told about guild applications (ADR-066). The <c>Locked</c> methods need the social gate; the
/// <c>Send</c> methods run outside it.
/// </summary>
internal sealed class ApplicationMessages(
    SocialState state,
    GuildRegistry registry,
    GuildApplicationBook applications,
    ShownCharacters shown,
    ISocialOutboundSink sink)
{
    public void CollectOnlineOfficersLocked(Guild guild, List<ulong> output)
    {
        for (int i = 0; i < guild.Members.Count; i++)
        {
            GuildMember member = guild.Members[i];
            if (GuildPermissions.CanManageApplications(member.Rank) && state.ById.TryGetValue(member.CharacterId, out SocialMember? online))
            {
                output.Add(online.ConnectionId);
            }
        }
    }

    public GuildApplicationsView BuildViewLocked(Guild guild)
    {
        List<GuildApplicationRecord> sorted = [.. applications.Of(guild.Id)];
        sorted.Sort(static (a, b) => b.CreatedUtc.CompareTo(a.CreatedUtc));

        int count = sorted.Count;
        GuildApplicantWire[] applicants = new GuildApplicantWire[count];
        for (int i = 0; i < count; i++)
        {
            GuildApplicationRecord application = sorted[i];
            ShownCharacter seen = shown.ShownLocked(
                application.CharacterId, application.CharacterName, application.Power, application.ClassId, 0L);
            applicants[i] = new GuildApplicantWire
            {
                Name = application.CharacterName,
                Power = seen.Power,
                ClassId = (HeroArchetypeClass)seen.ClassId,
                IsOnline = seen.Online,
                AppliedAtUnixMs = application.CreatedUtc.ToUnixTimeMilliseconds(),
            };
        }

        return new GuildApplicationsView(applicants);
    }

    /// <summary>Collects the new application list of each guild in <paramref name="guildIds"/> that has officers online.</summary>
    public void CollectUpdatesLocked(HashSet<Guid> guildIds, List<(ulong[] Officers, GuildApplicationsView View)> output)
    {
        foreach (Guid guildId in guildIds)
        {
            if (registry.TryGetLocked(guildId, out Guild guild))
            {
                List<ulong> officers = [];
                this.CollectOnlineOfficersLocked(guild, officers);
                if (officers.Count > 0)
                {
                    output.Add(([.. officers], this.BuildViewLocked(guild)));
                }
            }
        }
    }

    /// <summary>Gets what an online member is to be sent after their rank changed: the list, or its removal.</summary>
    public ApplicationSync? SyncForLocked(Guild guild, Guid characterId)
    {
        if (!state.ById.TryGetValue(characterId, out SocialMember? online))
        {
            return null;
        }

        return new ApplicationSync(
            online.ConnectionId, GuildPermissions.CanManageApplications(guild.RankOf(characterId)) ? this.BuildViewLocked(guild) : null);
    }

    public void Send(ReadOnlySpan<ulong> officers, GuildApplicationsView view)
    {
        if (officers.Length > 0)
        {
            sink.SendGuildApplications(officers, view);
        }
    }

    public void Send(ApplicationSync? sync)
    {
        if (sync is null)
        {
            return;
        }

        if (sync.View is null)
        {
            this.SendNone(sync.ConnectionId);
        }
        else
        {
            this.Send([sync.ConnectionId], sync.View);
        }
    }

    public void SendToOfficers(List<ulong> officers, GuildApplicationsView view) => this.Send(CollectionsMarshal.AsSpan(officers), view);

    public void SendUpdates(List<(ulong[] Officers, GuildApplicationsView View)> updates)
    {
        for (int i = 0; i < updates.Count; i++)
        {
            this.Send(updates[i].Officers, updates[i].View);
        }
    }

    public void SendNone(ulong connectionId) => this.Send([connectionId], new GuildApplicationsView([]));

    /// <summary>Sends an applicant the directory page they look at, which shows where they have applied.</summary>
    public void SendDirectory(ulong connectionId, GuildDirectoryView view) => sink.SendGuildDirectory(connectionId, view);
}
