// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain.Underground;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>How one kind of mine looks (ADR-194 D3, D4).</summary>
/// <param name="Floor">The tones of the floor of its caves.</param>
/// <param name="Wall">The rough rock of its walls.</param>
/// <param name="Air">The light of its air without night vision.</param>
/// <param name="Sheds">What hangs and falls in its caves.</param>
/// <param name="Dressing">What lies before its mouth on the surface.</param>
/// <param name="MouthLight">The colour of the glow of its mouth.</param>
/// <param name="HoldsWater">Whether still water lies in its caves.</param>
internal sealed record MineLook(
    FloorStyle Floor, WallStyle Wall, Vector3 Air, ParticleShed[] Sheds, MineDressing[] Dressing, ColorRgba MouthLight,
    bool HoldsWater);
