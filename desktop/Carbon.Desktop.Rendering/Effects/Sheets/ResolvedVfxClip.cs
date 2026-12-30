// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Sheets;

/// <summary>
/// Resolved GL-free descriptor combining a merged <see cref="VfxClipEntry"/> with its highest-precedence PNG
/// sheet path and precomputed frame slicing rectangles (ADR-048, ADR-069).
/// </summary>
internal sealed record ResolvedVfxClip(
    byte Id,
    string SheetPath,
    RectangleF[] Frames,
    Vector2 Origin,
    float Fps,
    float NaturalDuration,
    bool DefaultAdditive,
    bool Upright,
    float DefaultScale);
