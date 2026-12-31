// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>A rectangle of art pixels of one tone, the unit a shape of the sky is kept in once it is found.</summary>
internal readonly record struct CellRun(int X, int Y, int Width, int Height, byte Tone);
