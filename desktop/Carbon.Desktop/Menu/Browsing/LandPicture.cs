// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Menu.Browsing;

/// <summary>A painted map of the land of one seed: its pixels, north first, and the lands that cover most of it.</summary>
/// <param name="Side">Pixels along one edge of the square.</param>
/// <param name="Pixels">RGBA rows.</param>
/// <param name="Widest">The widest lands, the widest first.</param>
internal sealed record LandPicture(int Side, byte[] Pixels, BiomeKind[] Widest);
