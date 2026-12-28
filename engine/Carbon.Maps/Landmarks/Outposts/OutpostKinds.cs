// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>The stable names of each kind (ADR-205), known to the server that sends them and the client that reads them.</summary>
public static class OutpostKinds
{
    /// <summary>Gets the kind's id, the argument of the notices.</summary>
    public static string Id(OutpostKind kind) => kind switch
    {
        OutpostKind.GnollCamp => "gnoll_camp",
        OutpostKind.BrokenWatchtower => "broken_watchtower",
        OutpostKind.AshenAltar => "ashen_altar",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of outpost."),
    };

    /// <summary>Gets the kind with the id, if there is one.</summary>
    public static bool TryParse(string id, out OutpostKind kind)
    {
        foreach (OutpostKind each in Enum.GetValues<OutpostKind>())
        {
            if (string.Equals(Id(each), id, StringComparison.Ordinal))
            {
                kind = each;
                return true;
            }
        }

        kind = default;
        return false;
    }
}
