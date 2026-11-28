// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>Floating world-space damage, crit, heal, or loot popup readout.</summary>
internal readonly record struct FloatingCombatText(
    Vector2 Position,
    string Text,
    ColorRgba Color,
    float Scale,
    float RemainingSeconds);
