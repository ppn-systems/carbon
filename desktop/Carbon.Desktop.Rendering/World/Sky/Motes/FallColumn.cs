// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>One column of art pixels of a waterfall.</summary>
/// <param name="X">Column in art pixels.</param>
/// <param name="Lip">Row in art pixels where the water leaves the land.</param>
internal readonly record struct FallColumn(int X, int Lip);
