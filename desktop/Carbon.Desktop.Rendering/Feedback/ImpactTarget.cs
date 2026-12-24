// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation.Poses;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>The monster a hit landed on, as far as its impact needs to know.</summary>
/// <param name="Material">What it is made of.</param>
/// <param name="Away">Direction from the attacker to it (zero when the attacker is not in view).</param>
public readonly record struct ImpactTarget(ImpactMaterial Material, Vector2 Away);
