// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social.Guilds;
using Carbon.Combat.War;

namespace Carbon.Application.World.War.Matches;

/// <summary>
/// One guild war as this world hosts it: its life (<see cref="GuildWar"/>) and beside it the guilds as named when it was
/// declared and their fighters on the field. Only touched under the war world's lock.
/// </summary>
internal sealed class GuildWarMatch(GuildWar war, GuildWarGuild challenger, GuildWarGuild challenged)
{
    /// <summary>Gets the life of the war.</summary>
    public GuildWar War { get; } = war;

    /// <summary>Gets the sides: 0 the challenger, 1 the challenged guild.</summary>
    public GuildWarSide[] Sides { get; } = [new(challenger), new(challenged)];
}
