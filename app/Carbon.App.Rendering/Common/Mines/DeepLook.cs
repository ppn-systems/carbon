// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.Rendering.Common.Mines;

/// <summary>The look of one region of the underworld.</summary>
/// <param name="Wall">The face of its rock.</param>
/// <param name="Air">The light its air gives where no lamp reaches.</param>
/// <param name="Water">The colour of its water, 0..255 per channel.</param>
/// <param name="Shelf">The colour its water takes towards a shore.</param>
/// <param name="ShelfBlend">How far it takes it, 0..1.</param>
internal sealed record DeepLook(WallStyle Wall, Vector3 Air, Vector3 Water, Vector3 Shelf, float ShelfBlend);
