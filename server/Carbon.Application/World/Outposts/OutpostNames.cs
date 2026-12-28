// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Landmarks.Outposts;

namespace Carbon.Application.World.Outposts;

/// <summary>The stable names a client looks up for an outpost (ADR-205).</summary>
internal static class OutpostNames
{
    /// <summary>Gets the kind's id, the argument of the notices.</summary>
    public static string Id(OutpostKind kind) => kind switch
    {
        OutpostKind.BrokenWatchtower => "broken_watchtower",
        OutpostKind.AshenAltar => "ashen_altar",
        OutpostKind.GnollCamp or _ => "gnoll_camp",
    };

    /// <summary>Gets the localization key of the leader's name.</summary>
    public static string Leader(OutpostKind kind) => kind switch
    {
        OutpostKind.BrokenWatchtower => "outpost.broken_watchtower.leader",
        OutpostKind.AshenAltar => "outpost.ashen_altar.leader",
        OutpostKind.GnollCamp or _ => "outpost.gnoll_camp.leader",
    };
}
