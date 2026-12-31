// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>A thing under the rim that moves, so it is drawn anew each frame: a vine, a root or a loose stone.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="X">Column in art pixels.</param>
/// <param name="Y">Row in art pixels where it starts.</param>
/// <param name="Size">Length of a strand or side of a stone, in art pixels.</param>
/// <param name="Seed">What sets it apart from its neighbours.</param>
internal readonly record struct Hanging(HangingKind Kind, int X, int Y, int Size, int Seed);
