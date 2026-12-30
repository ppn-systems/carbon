// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Achievements.State;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Achievements;

/// <summary>Says what happened to a character's achievements and titles (ADR-108). Never called under a lock.</summary>
public sealed class AchievementAnnouncer
{
    private readonly IAchievementOutboundSink _sink;
    private readonly ISystemNoticeService _notices;
    private readonly IGuildChannel? _guild;

    /// <summary>Initializes a new instance of the <see cref="AchievementAnnouncer"/> class.</summary>
    /// <param name="sink">Outbound packets.</param>
    /// <param name="notices">The earned lines.</param>
    /// <param name="guild">Who hears a rare achievement.</param>
    public AchievementAnnouncer(IAchievementOutboundSink sink, ISystemNoticeService notices, IGuildChannel? guild = null)
    {
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _notices = notices ?? throw new ArgumentNullException(nameof(notices));
        _guild = guild;
    }

    /// <summary>Gives an arriving player the titles of everyone online.</summary>
    internal void Titles(ulong connectionId, PlayerTitleWire[] titles) =>
        _sink.SendPlayerTitles([connectionId], replace: true, titles);

    /// <summary>Tells the character's audience the title it holds.</summary>
    internal void Title(in AchievementView view)
    {
        if (view.Audience.Length > 0)
        {
            _sink.SendPlayerTitles(view.Audience, replace: false, [new PlayerTitleWire { Name = view.Name, TitleId = view.TitleId }]);
        }
    }

    /// <summary>Sends the achievements tab to its player, if online.</summary>
    internal void Tab(in AchievementView view, AchievementResult result = AchievementResult.Ok)
    {
        if (view.ConnectionId != 0UL)
        {
            _sink.SendAchievementsChangedEvent(view.ConnectionId, result, view.TitleId, view.Counters, view.Earned);
        }
    }

    /// <summary>Announces newly earned achievements, the rare ones to the guild too, and sends the tab.</summary>
    internal void Earned(in AchievementView view, List<AchievementDefinition> earned)
    {
        if (view.ConnectionId == 0UL)
        {
            return;
        }

        List<ulong> guild = [];
        for (int i = 0; i < earned.Count; i++)
        {
            _notices.Notify(view.ConnectionId, SystemNoticeKind.AchievementEarned, earned[i].Id);
            guild.Clear();
            if (earned[i].Rare && _guild?.TryCollectGuildRecipients(view.ConnectionId, guild) == true)
            {
                for (int m = 0; m < guild.Count; m++)
                {
                    _notices.Notify(guild[m], SystemNoticeKind.GuildAchievement, view.Name, earned[i].Id);
                }
            }
        }

        this.Tab(view);
    }
}
