// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// The inks of the tall pieces of the ruins. Stone and growth take their colours from the region the piece stands in, the
/// others are the same everywhere (<see cref="RuinPalette"/>).
/// </summary>
internal enum RuinInk : byte
{
    None,
    Edge,
    Hollow,
    StonePale,
    StoneLit,
    Stone,
    StoneShade,
    Band,
    Growth,
    GrowthLit,
    Soot,
    AshShade,
    Ash,
    AshLit,
    EmberDeep,
    Ember,
    EmberHot,
    WoodShade,
    Wood,
    WoodLit,
    ClothShade,
    Cloth,
    ClothLit,
    Rope,
    IronShade,
    Iron,
    IronLit,
    Clay,
    ClayShade,
}
