// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.World.Fishing;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// The moments of another's cast a shot can wait for (<c>see_wait</c>, <c>see_fight</c>, <c>see_catch</c>, <c>see_gotaway</c> and
/// <c>see_late</c>), read from what this client was told the way the renderer reads it.
/// </summary>
internal static class FishingSighting
{
    /// <summary>Gets whether some angler in view is at <paramref name="moment"/>.</summary>
    public static bool Shows(IReadOnlyList<RemoteEntityView> remotes, string moment)
    {
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].Kind == EntityKind.Player && Is(remotes[i].Cast, moment))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Is(in RemoteCast cast, string moment) => moment switch
    {
        "see_wait" => cast.Cast == SeenCast.Thrown && cast.Age >= 2.2f,
        // Only one who arrived after the throw is told the line lies there.
        "see_late" => cast.Cast == SeenCast.Lying && cast.Age >= 0.8f,
        "see_fight" => cast.Cast == SeenCast.Fighting && cast.Age >= 0.5f,
        "see_catch" => cast.Cast == SeenCast.Landed && cast.Age >= 1.7f && SeenCastStory.MomentOf(cast, still: false) == CastMoment.Hold,
        "see_gotaway" => cast.Cast == SeenCast.GotAway && cast.Age >= 0.62f && SeenCastStory.MomentOf(cast, still: false) == CastMoment.Snap,
        _ => throw new InvalidOperationException($"Unknown fishing sighting '{moment}'"),
    };
}
