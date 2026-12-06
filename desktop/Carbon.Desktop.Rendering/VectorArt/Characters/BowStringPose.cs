// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.VectorArt.Characters;

/// <summary>The drawn bow string and nocked arrow this frame (world units).</summary>
/// <param name="TopLimb">Upper limb tip.</param>
/// <param name="BottomLimb">Lower limb tip.</param>
/// <param name="Nock">Where the string is pulled to.</param>
/// <param name="ArrowTip">Arrow head.</param>
internal readonly record struct BowStringPose(Vector2 TopLimb, Vector2 BottomLimb, Vector2 Nock, Vector2 ArrowTip);
