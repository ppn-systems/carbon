// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Codex.Scenery;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Landmarks.Outposts;

namespace Carbon.App.Hud.Codex.Places;

/// <summary>
/// One built place of the codex. Its words are <c>codex_place.&lt;id&gt;.*</c>; a line it has no words for is left out.
/// </summary>
internal sealed record CodexPlace(string Id, CodexScene Scene)
{
    /// <summary>Gets the marks of the explored map that speak of this place.</summary>
    public MapLandmarkKind[] Marks { get; init; } = [];

    /// <summary>Gets whether the map keeps this very kind, so that the page says how many were found.</summary>
    public bool Counted { get; init; }

    /// <summary>Gets the mine this entry is, if it is one.</summary>
    public MineKind? Mine { get; init; }

    /// <summary>Gets the outpost this entry is, if it is one.</summary>
    public OutpostKind? Outpost { get; init; }

    /// <summary>Gets the numbers its words name, read from the rules the client has.</summary>
    public TextArg[] Numbers { get; init; } = [];

    public string Key { get; } = "codex_place." + Id;

    public string NameKey { get; } = "codex_place." + Id + ".name";
}
