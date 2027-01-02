// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Data;

namespace Carbon.App.Hud.Codex.Scenery;

/// <summary>
/// One thing standing in a codex picture: a prop, a structure or a person at a tile of the picture. A prop or a person stands
/// on its feet, a structure on the top left corner of its footprint.
/// </summary>
internal readonly record struct CodexStamp(MapPropKind Prop, StructureKind Structure, float X, float Y, ushort Npc = 0, bool Laid = false)
{
    /// <summary>A prop with its foot at <paramref name="x"/>, <paramref name="y"/> tiles.</summary>
    public static CodexStamp Of(MapPropKind prop, float x, float y) => new(prop, StructureKind.None, x, y);

    /// <summary>A broken wall of a ruin below, painted in cells: no picture file shows the walls laid there.</summary>
    public static CodexStamp BrokenWall(float x, float y) => new(MapPropKind.None, StructureKind.RuinedWall, x, y, Laid: true);

    /// <summary>The person of <paramref name="npc"/> with their feet at <paramref name="x"/>, <paramref name="y"/> tiles.</summary>
    public static CodexStamp Person(ushort npc, float x, float y) => new(MapPropKind.None, StructureKind.None, x, y, npc);

    /// <summary>A structure with its footprint's corner at <paramref name="x"/>, <paramref name="y"/> tiles.</summary>
    public static CodexStamp Of(StructureKind structure, float x, float y) => new(MapPropKind.None, structure, x, y);
}
