// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>JSON shape of <c>resources/config/outposts.json</c> (server-only, ADR-205 D3). Never served over config sync.</summary>
public sealed class OutpostDocument
{
    /// <summary>Gets or sets how near a player raises the garrison, in tiles.</summary>
    public required int RaiseTiles { get; init; }

    /// <summary>Gets or sets how far a player sees the place, in tiles.</summary>
    public required int ViewTiles { get; init; }

    /// <summary>Gets or sets how far every player is when the garrison leaves, in tiles.</summary>
    public required int LeaveTiles { get; init; }

    /// <summary>Gets or sets how far a guard follows from its post, in tiles.</summary>
    public required int LeashTiles { get; init; }

    /// <summary>Gets or sets how far a guard walks about its post, in tiles.</summary>
    public required int PatrolTiles { get; init; }

    /// <summary>Gets or sets the seconds before a garrison with losses is whole again.</summary>
    public required int RefillSeconds { get; init; }

    /// <summary>Gets or sets how near a player is told of a fall, in tiles.</summary>
    public required int NoticeTiles { get; init; }

    /// <summary>Gets or sets the fewest guards beside the leader.</summary>
    public required int MinGuards { get; init; }

    /// <summary>Gets or sets the most guards beside the leader.</summary>
    public required int MaxGuards { get; init; }

    /// <summary>Gets or sets who holds a gnoll camp.</summary>
    public required OutpostKindDocument GnollCamp { get; init; }

    /// <summary>Gets or sets who holds a broken watchtower.</summary>
    public required OutpostKindDocument BrokenWatchtower { get; init; }

    /// <summary>Gets or sets who holds an ashen altar.</summary>
    public required OutpostKindDocument AshenAltar { get; init; }

    /// <summary>Gets the holders of a kind.</summary>
    public OutpostKindDocument Of(OutpostKind kind) => kind switch
    {
        OutpostKind.BrokenWatchtower => this.BrokenWatchtower,
        OutpostKind.AshenAltar => this.AshenAltar,
        OutpostKind.GnollCamp or _ => this.GnollCamp,
    };
}
