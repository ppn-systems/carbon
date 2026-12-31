// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Shots.Shapes;

/// <summary>One rectangle of a shot in art pixels from its middle.</summary>
internal readonly record struct ShotCell(sbyte X, sbyte Y, byte Width, byte Height, ShotInk Ink);
