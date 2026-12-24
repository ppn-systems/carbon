// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social;
using Carbon.Combat.War;
using Carbon.Contracts.Social;

namespace Carbon.Application.World.War;

/// <summary>One guild war from challenge to the last fighter leaving (ADR-097). Only touched under the war world's lock.</summary>
internal sealed class GuildWarMatch(uint id, GuildWarGuild challenger, GuildWarGuild challenged)
{
    /// <summary>Gets the war id (never 0).</summary>
    public uint Id { get; } = id;

    /// <summary>Gets or sets the battlefield, taken when the challenge is accepted; -1 before that.</summary>
    public int Arena { get; set; } = -1;

    /// <summary>Gets the sides: 0 the challenger, 1 the challenged guild.</summary>
    public GuildWarSide[] Sides { get; } = [new(challenger), new(challenged)];

    /// <summary>Gets the score and flags.</summary>
    public GuildWarScoreboard Board { get; } = new();

    /// <summary>Gets or sets where the war stands.</summary>
    public GuildWarPhase Phase { get; set; } = GuildWarPhase.Challenged;

    /// <summary>Gets or sets the tick the current phase ends.</summary>
    public ulong PhaseEndTick { get; set; }

    /// <summary>Gets or sets how an ended war ended when neither side won: cancelled, declined, expired or draw.</summary>
    public GuildWarResult Outcome { get; set; }

    /// <summary>Gets or sets the winning side, or -1.</summary>
    public int Winner { get; set; } = -1;

    /// <summary>Gets the renown the war gave each side.</summary>
    public int[] Renown { get; } = new int[2];

    /// <summary>Gets the characters on their way to the field, with their side.</summary>
    public Dictionary<Guid, int> Arriving { get; } = new(GuildWarRules.MaxPerSide * 2);

    /// <summary>Gets or sets whether the sign-up list is out for the check of who is free.</summary>
    public bool Mustering { get; set; }

    /// <summary>Gets or sets the tick an empty side loses the war; 0 while both sides are there.</summary>
    public ulong ForfeitTick { get; set; }

    /// <summary>
    /// Gets the fighters whose connection dropped in the fight and who have not come back online since, with their side,
    /// the tick they would have stood up and the tick they dropped.
    /// </summary>
    public Dictionary<Guid, (int Side, ulong DownUntilTick, ulong DroppedTick)> Dropped { get; } = [];

    /// <summary>Gets the side of a guild, or -1.</summary>
    public int SideOf(Guid guildId) =>
        this.Sides[0].Guild.GuildId == guildId ? 0 : this.Sides[1].Guild.GuildId == guildId ? 1 : -1;
}
