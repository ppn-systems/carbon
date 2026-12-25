// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>Cells side by side in one row of the art grid that share a material and an arc segment.</summary>
internal readonly record struct RingRun(int Column, int Row, short Length, byte Segment, RingCell Cell);
