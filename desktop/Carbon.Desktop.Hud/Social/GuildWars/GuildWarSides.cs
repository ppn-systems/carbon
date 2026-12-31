// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Common;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.GuildWars;

/// <summary>The colours of the two sides of a war, and whose colour the card carries.</summary>
internal static class GuildWarSides
{
    /// <summary>Ours.</summary>
    internal static readonly ColorRgba Own = new(76, 146, 230, 255);

    /// <summary>Theirs.</summary>
    internal static readonly ColorRgba Enemy = HudCardColors.Bad;

    /// <summary>Gets the colour of the side that leads by score; none while neither does.</summary>
    internal static ColorRgba Leading(GuildWarView war)
    {
        ArgumentNullException.ThrowIfNull(war);
        return war.OwnScore > war.EnemyScore ? Own : war.EnemyScore > war.OwnScore ? Enemy : default;
    }
}
