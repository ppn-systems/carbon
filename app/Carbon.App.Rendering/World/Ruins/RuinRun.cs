// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>Cells of one ink side by side in a row of a picture.</summary>
internal readonly record struct RuinRun(short X, short Y, short Width, RuinInk Ink);
