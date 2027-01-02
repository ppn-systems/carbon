// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>A rectangle of cells of one ink: the same cells side by side in rows one under another.</summary>
internal readonly record struct RuinRun(short X, short Y, short Width, short Height, RuinInk Ink);
