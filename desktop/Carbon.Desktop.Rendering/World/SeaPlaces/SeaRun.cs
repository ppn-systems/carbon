// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>Cells of one ink side by side in a row of a picture, with how they sit in the water.</summary>
internal readonly record struct SeaRun(short X, short Y, short Width, SeaInk Ink, SeaSit Sit);
