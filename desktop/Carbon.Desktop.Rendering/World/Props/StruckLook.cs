// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>How a standing prop shows the last blow on it.</summary>
/// <param name="Trunk">Where the body is pushed.</param>
/// <param name="CrownX">Where the crown of a tree is pushed, sideways.</param>
/// <param name="HitFlash">The white of the blow, 0..1.</param>
/// <param name="ScaleY">The height of a bush that is squashed.</param>
/// <param name="Shine">The glint of a struck or half-broken rock, 0..1.</param>
internal readonly record struct StruckLook(Vector2 Trunk, float CrownX, float HitFlash, float ScaleY, float Shine);
